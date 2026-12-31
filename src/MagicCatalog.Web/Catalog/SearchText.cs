using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MagicCatalog.Web.Catalog;

/// <summary>Riduce nomi e ricerche alla stessa forma, così accenti, maiuscole e punteggiatura non contano.</summary>
public static partial class SearchText
{
    public static string Normalize(string text)
    {
        // Alcune carte giapponesi riportano la pronuncia tra parentesi, che nessuno scriverebbe: 脱（だっ）出.
        var source = Furigana().Replace(text, "").Replace("´", "").Normalize(NormalizationForm.FormKD);
        var result = new StringBuilder(source.Length);
        foreach (var rune in source.EnumerateRunes())
        {
            switch (rune.Value)
            {
                case >= 0x300 and <= 0x36F: // accenti latini
                case '\'' or '’' or '‘' or '`': // "Jace's" si trova anche scrivendo "jaces"
                    break;
                case 'æ' or 'Æ':
                    result.Append("ae");
                    break;
                case 'œ' or 'Œ':
                    result.Append("oe");
                    break;
                default:
                    if (Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark)
                    {
                        result.Append(Rune.ToLowerInvariant(rune));
                    }
                    else if (result.Length > 0 && result[^1] != ' ')
                    {
                        result.Append(' ');
                    }

                    break;
            }
        }

        // La ricomposizione serve ai segni sonori giapponesi: カ + ゛ torna ガ.
        return result.ToString().TrimEnd().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"[（(][\p{IsHiragana}\p{IsKatakana}]+[）)]")]
    private static partial Regex Furigana();
}
