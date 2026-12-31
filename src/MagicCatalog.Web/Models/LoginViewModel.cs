using System.ComponentModel.DataAnnotations;

namespace MagicCatalog.Web.Models;

public class LoginViewModel
{
    [Display(Name = "Nome utente")]
    [Required(ErrorMessage = "Inserisci il nome utente.")]
    public string UserName { get; set; } = "";

    [Display(Name = "Password")]
    [Required(ErrorMessage = "Inserisci la password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Resta collegato su questo dispositivo")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}
