using System;

namespace PX.Objects.HackathonDemo
{
	// Acuminator disable once PX1063 ExceptionWithoutSerializationConstructor Unit Tests
	public class MyDerivedExceptionType : SystemException
	{
		
	}

	public class Helper
	{
		public void DoSomething()
		{
			throw new MyDerivedExceptionType();
		}
	}
}
