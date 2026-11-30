using System.Text.Json;

namespace TalepYonetim.Requests.Application;

/// <summary>Enum values as the API contract spells them: camelCase strings (Program.cs JSON options).</summary>
internal static class ContractNames
{
    public static string Of<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    /// <summary>Exactly a contract name (ordinal, case-sensitive); numbers and other spellings are not.</summary>
    public static bool TryParse<TEnum>(string? text, out TEnum value)
        where TEnum : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(Of(candidate), text, StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }
}
