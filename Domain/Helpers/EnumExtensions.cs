using System.Text.RegularExpressions;

namespace Domain.Helpers
{
    public static class EnumExtensions
    {
        public static string ToApiString(this Enum value)
        {
            var valor = value.ToString();
            return Regex.Replace(valor, "([a-z0-9])([A-Z])", "$1_$2").ToUpperInvariant();
        }

        public static bool TryParseApi<TEnum>(string? texto, out TEnum value) where TEnum : struct, Enum
        {
            value = default;

            var normalizado = texto?.Replace("_", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalizado)) return false;

            return Enum.TryParse(normalizado, ignoreCase: true, out value)
                && Enum.IsDefined(value);
        }
    }
}
