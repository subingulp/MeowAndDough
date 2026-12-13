using System.Globalization;

namespace MeowAndDough
{
    /// <summary>
    /// Money is stored as integer "cents" (no float rounding drift). It is shown in Korean won:
    /// one stored unit = <see cref="WonPerUnit"/> won, so a 500 pizza reads "5,000원".
    /// </summary>
    public static class Money
    {
        public const int WonPerUnit = 10;

        public static string Format(int cents) =>
            ((long)cents * WonPerUnit).ToString("N0", CultureInfo.InvariantCulture) + "원";
    }
}
