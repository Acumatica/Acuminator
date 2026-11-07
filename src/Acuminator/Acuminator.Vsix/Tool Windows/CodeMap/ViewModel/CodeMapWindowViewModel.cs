#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Acuminator.Utilities.Common;
using Acuminator.Utilities.Roslyn.ProjectSystem;
using Acuminator.Vsix.ToolWindows.CodeMap.Filter;
using Acuminator.Vsix.Utilities;

using Community.VisualStudio.Toolkit;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Threading;

using static Microsoft.VisualStudio.Shell.VsTaskLibraryHelper;

using ThreadHelper = Microsoft.VisualStudio.Shell.ThreadHelper;

namespace Acuminator.Vsix.ToolWindows.CodeMap
{
	public partial class CodeMapWindowViewModel : ToolWindowViewModelBase
	{
		private long CodeMapRequestID
		{
			get => field;
			set 
			{
				unchecked 
				{
					field = value;
				}
			}
		}

		private readonly CodeMapDteEventsObserver _dteEventsObserver;
		private CancellationTokenSource? _cancellationTokenSource;

		public event EventHandler<FilterEventArgs>? AfterCodeMapTreeIsFiltered;

		public TreeBuilderBase TreeBuilder
		{
			get;
			internal set;
		}

		private CodeMapSubtreeSorter TreeSorter { get; } = new CodeMapSubtreeSorter();

		public IRootCandidateSymbolsRetriever RootSymbolsRetriever
		{
			get;
			internal set;
		}

		public ISemanticModelFactory SemanticModelFactory
		{
			get;
			internal set;
		}

		private DocumentModel? _documentModel;

		public DocumentModel? DocumentModel
		{
			get => _documentModel;
			private set 
			{
				if (!ReferenceEquals(_documentModel, value))
				{
					_documentModel = value;
					NotifyPropertyChanged();
				}
			}
		}

		public Document? Document => DocumentModel?.Document;

		public Workspace Workspace
		{
			get;
			private set;
		}

		private CodeMapDocChangesClassifier DocChangesClassifier { get; }

		/// <summary>
		/// Internal visibility flag for code map control. Serves as a workaround to hacky VS SDK which displays "Visible" in all other visibility properties for a hidden window.
		/// </summary>
		private bool IsVisible
		{
			get;
			set;
		}

		private TreeViewModel? _tree;

		public TreeViewModel? Tree
		{
			get => _tree;
			private set 
			{
				if (!ReferenceEquals(_tree, value))
				{
					_tree = value;
					NotifyPropertyChanged();
				}
			}
		}

		public FilterViewModel FilterVM { get; }

		private bool _isCalculating;

		public bool IsCalculating
		{
			get => _isCalculating;
			internal set 
			{
				if (_isCalculating != value)
				{
					_isCalculating = value;
					NotifyPropertyChanged();
				}
			}
		}

		public Command RefreshCodeMapCommand { get; }

		public Command ExpandOrCollapseAllCommand { get; }

		#region Sort Node Children Commands
		public Command SortNodeChildrenByNameAscendingCommand { get; }

		public Command SortNodeChildrenByNameDescendingCommand { get; }

		public Command SortNodeChildrenByDeclarationOrderAscendingCommand { get; }

		public Command SortNodeChildrenByDeclarationOrderDescendingCommand { get; }
		#endregion

		#region Sort Node Descendants Commands
		public Command SortNodeDescendantsByNameAscendingCommand { get; }

		public Command SortNodeDescendantsByNameDescendingCommand { get; }

		public Command SortNodeDescendantsByDeclarationOrderAscendingCommand { get; }

		public Command SortNodeDescendantsByDeclarationOrderDescendingCommand { get; }
		#endregion

		public GeneralOptionsPage? GeneralOptions { get; private set; }

		public CodeMapOptionsPage? CodeMapOptions { get; private set; }

		private CodeMapWindowViewModel(Workspace workspace, IWpfTextView wpfTextView, Document document, 
									   GeneralOptionsPage? generalOptions, CodeMapOptionsPage? codeMapOptions) :
								 this(workspace, generalOptions, codeMapOptions)
		{
			DocumentModel = new DocumentModel(wpfTextView, document);
		}

		/// <summary>
		/// Constructor to create an empty Code Map view model if no suitable active document is available, for example on solution opening
		/// </summary>
		private CodeMapWindowViewModel(Workspace workspace, GeneralOptionsPage? generalOptions, CodeMapOptionsPage? codeMapOptions)
		{
			Workspace = workspace.CheckIfNull();
			GeneralOptions = generalOptions;
			CodeMapOptions = codeMapOptions;

			RootSymbolsRetriever = new RootCandidateSymbolsRetrieverDefault();
			SemanticModelFactory = new SemanticModelFactoryDefault();
			TreeBuilder = new DefaultCodeMapTreeBuilder();
			DocChangesClassifier = new CodeMapDocChangesClassifier(this);

			IsVisible = true;
			Tree = TreeBuilder.CreateEmptyCodeMapTree(this);
			FilterVM = new FilterViewModel();
			FilterVM.FilterChanged += FilterVM_FilterChanged;

			RefreshCodeMapCommand = 
				new Command(p =>
				{
					var refreshCodeMapAction = () => RefreshCodeMapAsync();
					refreshCodeMapAction.FileAndForgetAcuminatorTask($"vs/{AcuminatorVSPackage.PackageName}/" +
																	 $"{nameof(CodeMapWindowViewModel)}/{nameof(RefreshCodeMapAsync)}");
				});
			ExpandOrCollapseAllCommand = new Command(p => ExpandOrCollapseNodeDescendants(p as TreeNodeViewModel));

			SortNodeChildrenByNameAscendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Alphabet, SortDirection.Ascending, sortDescendants: false));
			SortNodeChildrenByNameDescendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Alphabet, SortDirection.Descending, sortDescendants: false));
			SortNodeChildrenByDeclarationOrderAscendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Declaration, SortDirection.Ascending, sortDescendants: false));
			SortNodeChildrenByDeclarationOrderDescendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Declaration, SortDirection.Descending, sortDescendants: false));

			SortNodeDescendantsByNameAscendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Alphabet, SortDirection.Ascending, sortDescendants: true));
			SortNodeDescendantsByNameDescendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Alphabet, SortDirection.Descending, sortDescendants: true));
			SortNodeDescendantsByDeclarationOrderAscendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Declaration, SortDirection.Ascending, sortDescendants: true));
			SortNodeDescendantsByDeclarationOrderDescendingCommand =
				new Command(p => SortNodes(p as TreeNodeViewModel, SortType.Declaration, SortDirection.Descending, sortDescendants: true));

			Workspace.WorkspaceChanged += OnWorkspaceChanged;

			_dteEventsObserver = new CodeMapDteEventsObserver(this);
		}

		public static CodeMapWindowViewModel InitCodeMap(Workspace workspace, IWpfTextView? wpfTextView, Document? document, 
														 GeneralOptionsPage? generalOptions, CodeMapOptionsPage? codeMapOptions)
		{
			var codeMapViewModel = wpfTextView != null && document != null
				? new CodeMapWindowViewModel(workspace, wpfTextView, document, generalOptions, codeMapOptions)
				: new CodeMapWindowViewModel(workspace, generalOptions, codeMapOptions);

			if (!codeMapViewModel._dteEventsObserver.SubscribedOnVsEventsSuccessfully)
			{
				VS.MessageBox.Show(line1: VSIXResource.CodeMap_FailedToSubscribeOnVsEvents_ErrorMessage,
								   line2: VSIXResource.CreateIssue_Message, icon: OLEMSGICON.OLEMSGICON_WARNING,
								   buttons: OLEMSGBUTTON.OLEMSGBUTTON_OK);
			}

			if (codeMapViewModel.DocumentModel != null)
			{
				var buildCodeMapAction = () => codeMapViewModel.BuildCodeMapAsync();
				buildCodeMapAction.FileAndForgetAcuminatorTask($"vs/{AcuminatorVSPackage.PackageName}/" +
															   $"{nameof(CodeMapWindowViewModel)}/{nameof(BuildCodeMapAsync)}");
			}

			return codeMapViewModel;
		}

		public void SortNodes(TreeNodeViewModel? node, SortType sortType, SortDirection sortDirection, bool sortDescendants)
		{
			if (node == null)
				return;

			if (sortDescendants)
			{
				TreeSorter.SortSubtree(node, sortType, sortDirection);
				node.ExpandOrCollapseAll(expand: true);
			}
			else
			{
				TreeSorter.SortChildren(node, sortType, sortDirection);
				node.IsExpanded = true;
			}
		}

		public override void FreeResources()
		{
			base.FreeResources();

			var cancellationTokenSourceToDispose = Interlocked.Exchange(ref _cancellationTokenSource, value: null);

			cancellationTokenSourceToDispose?.CancelSafely();
			cancellationTokenSourceToDispose?.Dispose();

			CodeMapRequestID++;
			DocumentModel = null;

			if (Workspace != null)
			{
				Workspace.WorkspaceChanged -= OnWorkspaceChanged;
			}

			_dteEventsObserver.UnsubscribeEvents();
		}

		internal async Task RefreshCodeMapOnWindowOpeningAsync(IWpfTextView? activeWpfTextView = null, Document? activeDocument = null)
		{
			if (!ThreadHelper.CheckAccess())
			{
				await AcuminatorVSPackage.JTF.SwitchToMainThreadAsync();
			}

			IsCalculating = false;
			FilterVM.IsFiltering = false;
			await RefreshCodeMapAsync(activeWpfTextView, activeDocument);
		}

		private async Task RefreshCodeMapAsync(IWpfTextView? activeWpfTextView = null, Document? activeDocument = null)
		{
			if (IsCalculating || FilterVM.IsFiltering)
				return;

			if (!ThreadHelper.CheckAccess())
			{
				await AcuminatorVSPackage.JTF.SwitchToMainThreadAsync();
			}

			var activeWpfTextViewTask = activeWpfTextView != null
				? Task.FromResult<IWpfTextView?>(activeWpfTextView)
				: AcuminatorVSPackage.Instance.GetWpfTextViewAsync();

			await RefreshCodeMapInternalAsync(activeWpfTextViewTask, activeDocument);
		}

		[SuppressMessage("Usage", "VSTHRD003:Avoid awaiting foreign Tasks", Justification = "Task is part of implementation")]
		private async Task RefreshCodeMapInternalAsync(Task<IWpfTextView?>? activeWpfTextViewTask, Document? activeDocument = null)
		{
			await ClearCodeMapAsync();
			var currentWorkspace = await AcuminatorVSPackage.Instance.GetVSWorkspaceAsync();

			if (currentWorkspace == null)
				return;

			Workspace = currentWorkspace;
			IWpfTextView? activeWpfTextView = activeWpfTextViewTask != null
				? await activeWpfTextViewTask
				: null;

			if (activeWpfTextView == null)
				return;

			activeDocument = activeDocument ?? activeWpfTextView.TextSnapshot.GetOpenDocumentInCurrentContextWithChanges();

			if (activeDocument == null)
				return;

			CodeMapRequestID++;
			DocumentModel = new DocumentModel(activeWpfTextView, activeDocument);
			await BuildCodeMapAsync();
		}

		[SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Method is event handler")]
		private async void OnWorkspaceChanged(object sender, WorkspaceChangeEventArgs e)
		{
			var documentSnapshot = Document;

			if (e?.DocumentId == null || sender is not Workspace newWorkspace || documentSnapshot == null)
				return;

			if (!IsVisible || e.IsActiveDocumentCleared(documentSnapshot))
			{
				await ClearCodeMapAsync();
				return;
			}
			else if (e.IsActiveDocumentChanged(documentSnapshot))
			{
				return;
			}
			else if (e.IsDocumentTextChanged(documentSnapshot))
			{
				await HandleWorkspaceChangesAsync(newWorkspace, e.NewSolution, e.DocumentId, onlyActiveDocumentWasChanged: true);
			}
			else if (documentSnapshot?.Project is { } project && (project.Id == e.ProjectId || !project.IsFullyLoadedProject()) &&
					(e.IsProjectStatusInSolutionChanged() || e.IsProjectMetadataChanged()))
			{
				await HandleWorkspaceChangesAsync(newWorkspace, e.NewSolution, documentSnapshot.Id, onlyActiveDocumentWasChanged: false);
			}
		}

		private async Task HandleWorkspaceChangesAsync(Workspace newWorkspace, Microsoft.CodeAnalysis.Solution newSolution,
													   DocumentId activeDocumentID, bool onlyActiveDocumentWasChanged)
		{
			Workspace = newWorkspace;
			Document? changedDocument = newSolution.GetDocument(activeDocumentID);
			var documentModelSnapshot = DocumentModel;
			Document? oldDocument = documentModelSnapshot?.Document;
			SyntaxNode? oldRoot = documentModelSnapshot?.Root;
			
			long codeMapRequestIdForThisWorkspaceChanges = ++CodeMapRequestID;

			if (changedDocument == null || oldDocument == null)
			{
				await ClearCodeMapAsync();
				return;
			}

			CodeMapRefreshMode recalculateCodeMapMode;

			if (oldRoot == null)
			{
				// The previous build has not loaded the document yet (or failed). The document changed, so restart the build
				// with the changed document instead of cancelling it and leaving the Code Map empty.
				recalculateCodeMapMode = CodeMapRefreshMode.Recalculate;
			}
			else if (onlyActiveDocumentWasChanged)
			{
				try
				{
					var newRoot = await changedDocument.GetSyntaxRootAsync(AcuminatorVSPackage.Instance?.DisposalToken ?? default);
					recalculateCodeMapMode = newRoot == null
						? CodeMapRefreshMode.Clear
						: CodeMapRefreshMode.Recalculate;

					if (codeMapRequestIdForThisWorkspaceChanges != CodeMapRequestID)
						return;     // A new workspace change has been triggered while this one was being processed. Discard the result of this workspace change.

					if (newRoot != null && Tree != null)
					{
						recalculateCodeMapMode = await DocChangesClassifier.ShouldRefreshCodeMapAsync(oldDocument, newRoot,
																								  changedDocument, AcuminatorVSPackage.Instance?.DisposalToken ?? default);
					}
				}
				catch (OperationCanceledException)
				{
					// If the package disposal token is canceled, return unconditionally to avoid throwing an exception during VS shutdown
					return;
				}
			}
			else
				recalculateCodeMapMode = CodeMapRefreshMode.Recalculate;

			if (recalculateCodeMapMode == CodeMapRefreshMode.NoRefresh || !ReferenceEquals(documentModelSnapshot, DocumentModel) ||
				codeMapRequestIdForThisWorkspaceChanges != CodeMapRequestID)    // discard stale document model
			{
				return;
			}

			await ClearCodeMapAsync();

			if (recalculateCodeMapMode == CodeMapRefreshMode.Recalculate && DocumentModel?.WpfTextView is { } documentWpfTextView &&
				codeMapRequestIdForThisWorkspaceChanges == CodeMapRequestID)
			{
				DocumentModel = new DocumentModel(documentWpfTextView, changedDocument);
				var buildCodeMapAction = () => BuildCodeMapAsync();
				buildCodeMapAction.FileAndForgetAcuminatorTask($"vs/{AcuminatorVSPackage.PackageName}/{nameof(CodeMapWindowViewModel)}/{nameof(BuildCodeMapAsync)}");
			}
		}

		private async Task ClearCodeMapAsync()
		{
			if (!ThreadHelper.CheckAccess())
				await AcuminatorVSPackage.JTF.SwitchToMainThreadAsync();

			ClearCodeMapOnUiThread();
		}

		private void ClearCodeMapOnUiThread()
		{
			if (!ThreadHelper.CheckAccess())
				return;

			_cancellationTokenSource?.CancelSafely();
			Tree?.Clear();
			Tree = null;
		}

		private async Task BuildCodeMapAsync()
		{
			if (DocumentModel == null)
				return;

			var currentCts = CancellationTokenSource.CreateTokenSourceLinkedToPackage();
			var previousCts = Interlocked.Exchange(ref _cancellationTokenSource, currentCts);
			previousCts?.CancelSafely();														// cancel only, the using in its own build will disposes it

			try
			{
				using (currentCts)
				{
					CancellationToken cancellationToken = currentCts.Token;

					// Go to main UI thread
					if (!ThreadHelper.CheckAccess())
					{
						await AcuminatorVSPackage.JTF.SwitchToMainThreadAsync();
					}

					if (AcuminatorVSPackage.Instance != null)
					{
						// Try to re-initialize options pages on the UI thread if they were not initialized before
						GeneralOptions ??= AcuminatorVSPackage.Instance.TryGetGeneralOptionsPage() ??
										   await AcuminatorVSPackage.Instance.GetGeneralOptionsPageAsync();
						CodeMapOptions ??= AcuminatorVSPackage.Instance.TryGetCodeMapOptionsPage() ??
										   await AcuminatorVSPackage.Instance.GetCodeMapOptionsPageAsync();
					}

					// Go to background thread to avoid blocking UI thread during code map calculation
					IsCalculating = true;
					await TaskScheduler.Default;
					
					var documentModelSnapshot = DocumentModel;

					if (documentModelSnapshot == null)
						return;

					bool isSuccess = await documentModelSnapshot.LoadCodeFileDataAsync(RootSymbolsRetriever, SemanticModelFactory, cancellationToken)
																.ConfigureAwait(false);

					if (!isSuccess || cancellationToken.IsCancellationRequested || !documentModelSnapshot.IsCodeFileDataLoaded || 
						!ReferenceEquals(documentModelSnapshot, DocumentModel))
					{
						return;
					}

					FilterOptions filterOptions = FilterVM.CreateFilterOptionsFromCurrentFilter();
					TreeViewModel? newTreeVM = TreeBuilder.BuildCodeMapTree(this, filterOptions, cancellationToken);

					if (newTreeVM == null)
						return;

					await AcuminatorVSPackage.JTF.SwitchToMainThreadAsync();

					// Check that the cancellation token source are still the same as when the build started. 
					// If not, then another build has started and we should not update the tree with the old result.
					if (cancellationToken.IsCancellationRequested || !ReferenceEquals(_cancellationTokenSource, currentCts))
						return;

					Tree = newTreeVM;
					AfterCodeMapTreeIsFiltered?.Invoke(this, new FilterEventArgs(filterOptions, oldFilterText: null));
				}
			}
			catch (OperationCanceledException)
			{

			}
			finally
			{
				if (!ThreadHelper.CheckAccess())
				{
					await AcuminatorVSPackage.JTF.SwitchToMainThreadAsync();
				}

				if (ReferenceEquals(_cancellationTokenSource, currentCts))
					_cancellationTokenSource = null;

				if (_cancellationTokenSource == null)	// The final build operation clears the flag
					IsCalculating = false;
			}
		}

		private void ExpandOrCollapseNodeDescendants(TreeNodeViewModel? node)
		{
			node?.ExpandOrCollapseAll(expand: !node.IsExpanded);
		}

		protected override void OnVsColorThemeChanged(ThemeChangedEventArgs e)
		{
			base.OnVsColorThemeChanged(e);

			// VS theme is refreshed for all nodes, not only for visible ones
			if (Tree?.AllItems.Count is null or 0)
				return;

			foreach (var node in Tree.AllItems)
				node.OnVsColorThemeChanged(e);
		}

		private void FilterVM_FilterChanged(object sender, FilterEventArgs e)
		{
			Tree?.RefreshNodesVisibleInFilter(e.FilterOptions);

			AfterCodeMapTreeIsFiltered?.Invoke(this, e);
		}
	}
}
