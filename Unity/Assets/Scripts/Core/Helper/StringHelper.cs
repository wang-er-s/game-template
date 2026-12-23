using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ET
{
	public static class StringHelper
	{
		// 数字缩写单位配置（静态只读，避免重复创建）
		// 使用 double 类型以兼容 long 和 double 两种方法
		[StaticField]
		private static readonly (double Divisor, string Suffix)[] NumberUnits = new[]
		{
			(1_000_000_000_000.0, "T"), // Trillion
			(1_000_000_000.0, "B"), // Billion
			(1_000_000.0, "M"), // Million
			(1_000.0, "K") // Thousand
		};

		public static IEnumerable<byte> ToBytes(this string str)
		{
			byte[] byteArray = Encoding.Default.GetBytes(str);
			return byteArray;
		}

		public static byte[] ToByteArray(this string str)
		{
			byte[] byteArray = Encoding.Default.GetBytes(str);
			return byteArray;
		}

		public static byte[] ToUtf8(this string str)
		{
			byte[] byteArray = Encoding.UTF8.GetBytes(str);
			return byteArray;
		}

		public static byte[] HexToBytes(this string hexString)
		{
			if (hexString.Length % 2 != 0)
			{
				throw new ArgumentException(String.Format(CultureInfo.InvariantCulture, "The binary key cannot have an odd number of digits: {0}",
					hexString));
			}

			var hexAsBytes = new byte[hexString.Length / 2];
			for (int index = 0; index < hexAsBytes.Length; index++)
			{
				string byteValue = "";
				byteValue += hexString[index * 2];
				byteValue += hexString[index * 2 + 1];
				hexAsBytes[index] = byte.Parse(byteValue, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
			}

			return hexAsBytes;
		}

		public static string Fmt(this string text, params object[] args)
		{
			return string.Format(text, args);
		}

		public static string ListToString<T>(this List<T> list)
		{
			StringBuilder sb = new StringBuilder();
			foreach (T t in list)
			{
				sb.Append(t);
				sb.Append(",");
			}

			return sb.ToString();
		}

		public static string ArrayToString<T>(this T[] args)
		{
			if (args == null)
			{
				return "";
			}

			string argStr = " [";
			for (int arrIndex = 0; arrIndex < args.Length; arrIndex++)
			{
				argStr += args[arrIndex];
				if (arrIndex != args.Length - 1)
				{
					argStr += ", ";
				}
			}

			argStr += "]";
			return argStr;
		}

		public static int GetIntHashCode(this string str)
		{
			const int fnvPrime = 16777619;
			int hash = 216611; // FNV偏移基础值

			foreach (char c in str)
			{
				hash ^= c; // XOR当前字符
				hash *= fnvPrime; // 乘以质数
			}

			return hash;
		}

		public static string ArrayToString<T>(this T[] args, int index, int count)
		{
			if (args == null)
			{
				return "";
			}

			string argStr = " [";
			for (int arrIndex = index; arrIndex < count + index; arrIndex++)
			{
				argStr += args[arrIndex];
				if (arrIndex != args.Length - 1)
				{
					argStr += ", ";
				}
			}

			argStr += "]";
			return argStr;
		}

		public static string GetFormatTime(int second)
		{
			var time = TimeSpan.FromSeconds(second);
			if (time.Days > 0)
			{
				return time.ToString(@"d\.hh");
			}

			return time.ToString(@"hh\:mm\:ss");
		}

		public static string GetFormatNumber(long number)
		{
			// format with engish

			return number.ToString();
		}

		/// <summary>
		/// 将数字缩写为K、M、B、T等形式
		/// </summary>
		/// <param name="number">要缩写的数字</param>
		/// <param name="threshold">缩写阈值，小于此值不缩写，默认1000</param>
		/// <param name="precision">小数位精度，默认1位</param>
		/// <returns>缩写后的字符串</returns>
		public static string AbbreviateNumberPrecise(long number, long threshold = 1000, int precision = 1)
		{
			// 如果数字小于阈值，直接返回原数字
			if (number < threshold)
			{
				return number.ToString();
			}

			// 遍历单位，找到合适的缩写
			foreach (var unit in NumberUnits)
			{
				if (number >= unit.Divisor)
				{
					double value = number / unit.Divisor;

					// 根据精度格式化数字
					string format = precision > 0 ? $"F{precision}" : "F0";
					string formattedValue = value.ToString(format);

					// 移除多余的尾随零和小数点
					if (precision > 0)
					{
						formattedValue = formattedValue.TrimEnd('0').TrimEnd('.');
					}

					return formattedValue + unit.Suffix;
				}
			}

			// 如果没有匹配到任何单位，返回原数字
			return number.ToString();
		}

		/// <summary>
		/// 将数字缩写为K、M、B、T等形式（double版本）
		/// </summary>
		/// <param name="number">要缩写的数字</param>
		/// <param name="threshold">缩写阈值，小于此值不缩写，默认1000</param>
		/// <param name="precision">小数位精度，默认1位</param>
		/// <returns>缩写后的字符串</returns>
		public static string AbbreviateNumberPrecise(double number, double threshold = 1000, int precision = 1)
		{
			// 如果数字小于阈值，直接返回原数字（整数形式）
			if (number < threshold)
			{
				return ((long)number).ToString();
			}

			// 遍历单位，找到合适的缩写
			foreach (var unit in NumberUnits)
			{
				if (number >= unit.Divisor)
				{
					double value = number / unit.Divisor;

					// 根据精度格式化数字
					string format = precision > 0 ? $"F{precision}" : "F0";
					string formattedValue = value.ToString(format);

					// 移除多余的尾随零和小数点
					if (precision > 0)
					{
						formattedValue = formattedValue.TrimEnd('0').TrimEnd('.');
					}

					return formattedValue + unit.Suffix;
				}
			}

			// 如果没有匹配到任何单位，返回原数字
			return ((long)number).ToString();
		}
	}
}