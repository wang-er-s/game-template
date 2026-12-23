using System;

namespace ET
{
	[Flags]
	public enum SceneType : long
	{
		None = 0,
		Root = 1,
		C_Launch = 1L << 30,
		C_Main = 1L << 31,
		C_Game = 1L << 35,

		All = long.MaxValue,
	}

	public static class SceneTypeHelper
	{
		public static bool HasSameFlag(this SceneType a, SceneType b)
		{
			if (((ulong)a & (ulong)b) == 0)
			{
				return false;
			}

			return true;
		}
	}
}