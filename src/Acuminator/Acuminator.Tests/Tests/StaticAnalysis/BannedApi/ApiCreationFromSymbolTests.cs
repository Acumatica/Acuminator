#nullable enable

using System;
using System.Linq;

using Acuminator.Tests.Helpers;
using Acuminator.Utilities.BannedApi;
using Acuminator.Utilities.BannedApi.Model;

using FluentAssertions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using PX.Common;

using Xunit;

namespace Acuminator.Tests.Tests.StaticAnalysis.BannedApi;

public class ApiCreationFromSymbolTests
{
	private const string BanReason = "Usage of this API is forbidden.";

	[Theory]
	[EmbeddedFileData("ApiWithErrorTypes.cs")]
	public void Api_Created_FromErrorType_CorrectDocIdPrefix(string source)
	{
		var (compilation, type) = PrepareCompilationAndGetExistingType(source);
		var errorType = CreateTopLevelErrorType(compilation, type);
		string? roslynDocID = errorType.GetDocumentationCommentId();

		roslynDocID.Should().NotBeNullOrWhiteSpace();
		roslynDocID![0].Should().Be(ApiConstants.Format.Chars.ErrorDocIdPrefix);

		var api = new Api(errorType, ApiBanKind.ISV, BanReason);

		api.Kind.Should().Be(ApiKind.Type);
		api.DocID.Should().Be("T:PX.Objects.HackathonDemo.Missing");
		api.FullName.Should().Be("PX.Objects.HackathonDemo.Missing");
		api.Namespace.Should().Be("PX.Objects.HackathonDemo");
		api.TypeName.Should().Be("Missing");
		api.RawApiData.Should().Be($"T:PX.Objects.HackathonDemo-Missing {ApiBanKind.ISV} {BanReason}");
	}

	[Theory]
	[EmbeddedFileData("ApiWithErrorTypes.cs")]
	public void Api_Created_FromErrorType_SameAs_Api_Created_ThroughRawData(string source)
	{
		var (compilation, type) = PrepareCompilationAndGetExistingType(source);
		var errorType = CreateTopLevelErrorType(compilation, type);

		var apiFromErrorType = new Api(errorType, ApiBanKind.ISV, BanReason);
		var apiFromRawData = new Api(apiFromErrorType.RawApiData);

		apiFromRawData.DocID.Should().Be(apiFromErrorType.DocID);
		apiFromRawData.Kind.Should().Be(apiFromErrorType.Kind);
		apiFromRawData.FullTypeName.Should().Be(apiFromErrorType.FullTypeName);
		apiFromRawData.BanKind.Should().Be(apiFromErrorType.BanKind);
		apiFromRawData.BanReason.Should().Be(apiFromErrorType.BanReason);
		apiFromRawData.Should().Be(apiFromErrorType);
	}

	[Theory]
	[InlineData("", ApiKind.Type, "T:PX.Objects.HackathonDemo.Existing", "T:PX.Objects.HackathonDemo-Existing General")]
	[InlineData("DoWork", ApiKind.Method, "M:PX.Objects.HackathonDemo.Existing.DoWork(System.Int32)", "M:PX.Objects.HackathonDemo-Existing.DoWork(System.Int32) General")]
	[InlineData("Field", ApiKind.Field, "F:PX.Objects.HackathonDemo.Existing.Field", "F:PX.Objects.HackathonDemo-Existing.Field General")]
	[InlineData("Property", ApiKind.Property, "P:PX.Objects.HackathonDemo.Existing.Property", "P:PX.Objects.HackathonDemo-Existing.Property General")]
	[InlineData("Changed", ApiKind.Event, "E:PX.Objects.HackathonDemo.Existing.Changed", "E:PX.Objects.HackathonDemo-Existing.Changed General")]
	public void Api_Creation_FromResolvedSymbols(string memberName, ApiKind expectedApiKind, string expectedDocID,
												 string expectedRawApiData)
	{
		const string source = 
			"""
			namespace PX.Objects.HackathonDemo
			{
				public class Existing
				{
					public int Field;

					public int Property { get; set; }

					public event System.EventHandler Changed;

					public void DoWork(int value) { }
				}
			}
			""";

		var (compilation, type) = PrepareCompilationAndGetExistingType(source);

		ISymbol? symbol = memberName.IsNullOrWhiteSpace()
			? type
			: GetMember(type, memberName);
		symbol.Should().NotBeNull();

		string? roslynDocID = symbol!.GetDocumentationCommentId();
		roslynDocID.Should().NotBeNullOrWhiteSpace();

		var api = new Api(symbol, ApiBanKind.General, apiBanReason: null);

		api.Kind.Should().Be(expectedApiKind);
		api.DocID.Should().Be(roslynDocID);
		api.DocID.Should().Be(expectedDocID);
		api.RawApiData.Should().Be(expectedRawApiData);
	}

	private static (CSharpCompilation Compilation, INamedTypeSymbol ExistingType) PrepareCompilationAndGetExistingType(string source)
	{
		var syntaxTree = CSharpSyntaxTree.ParseText(source.CheckIfNullOrWhiteSpace());
		var coreLibraryReference = MetadataReference.CreateFromFile(typeof(object).Assembly.Location).CheckIfNull();

		string testAssemblyName = "ApiTests" + Guid.NewGuid().ToString();
		var compilation = CSharpCompilation.Create(testAssemblyName, [syntaxTree], [coreLibraryReference]).CheckIfNull();
		var existingType = compilation.GetTypeByMetadataName("PX.Objects.HackathonDemo.Existing") ??
						   throw new InvalidOperationException("Failed to find the test type \"PX.Objects.HackathonDemo.Existing\"");
		return (compilation, existingType);
	}

	private INamedTypeSymbol CreateTopLevelErrorType(Compilation compilation, INamedTypeSymbol type) =>
		compilation.CreateErrorTypeSymbol(type.ContainingNamespace, "Missing", arity: 0);

	private ISymbol? GetMember(INamedTypeSymbol type, string memberName) => type.GetMembers(memberName).FirstOrDefault();
}
