using MagicCatalog.Web.Catalog;

namespace MagicCatalog.Tests;

public class SearchTextTests
{
    [Theory(DisplayName = "F1: maiuscole, accenti, punteggiatura e pronuncia giapponese non contano nella ricerca")]
    [InlineData("Jace's Ruse", "jaces ruse")]
    [InlineData("Lim-Dûl's Vault", "lim dul's vault")]
    [InlineData("Æther Vial", "aether  VIAL ")]
    [InlineData("Libertà", "liberta")]
    [InlineData("ニッサ", "ﾆｯｻ")]
    [InlineData("Tarmogoyf", "Ｔａｒｍｏｇｏｙｆ")]
    [InlineData("脱（だっ）出（しゅつ）トンネル", "脱出トンネル")]
    [InlineData("ガ", "ｶﾞ")]
    public void EquivalentTextsAreEqual(string one, string other) =>
        Assert.Equal(SearchText.Normalize(one), SearchText.Normalize(other));

    [Fact(DisplayName = "F1: i segni sonori giapponesi distinguono i nomi")]
    public void JapaneseVoicingMarksMatter() =>
        Assert.NotEqual(SearchText.Normalize("カ"), SearchText.Normalize("ガ"));
}
