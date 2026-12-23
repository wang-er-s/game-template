using System;

namespace ET
{
	[AttributeUsage(AttributeTargets.Class)]
	public class ConfigAttribute: BaseAttribute
	{
	}
	
	[AttributeUsage(AttributeTargets.Class)]
	public class JsonConfigAttribute: BaseAttribute
	{
	}
}