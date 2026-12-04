using System;

namespace EnergyVision.Compat
{
    /// <summary>
    /// .NET Framework 4.8 兼容方法，对应 .NET Core / .NET 5+ 中的
    /// Math.Clamp、double.IsFinite、Array.Fill。
    /// </summary>
    internal static class Num
    {
        public static double Clamp(double value, double min, double max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }

        public static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        public static void Fill<T>(T[] array, T value)
        {
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = value;
            }
        }
    }
}

namespace System.Runtime.CompilerServices
{
    /// <summary>.NET Framework 4.8 下启用 C# 9 init 访问器所需。</summary>
    internal static class IsExternalInit
    {
    }
}
