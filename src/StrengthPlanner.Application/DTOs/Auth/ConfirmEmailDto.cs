using System.ComponentModel.DataAnnotations;

namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>The two values a link from a message carries.</summary>
public class ConfirmEmailDto
{
    // Tekst, a ne Guid: link nosi id bez crtica, koji JSON čitač ne prima kao Guid, a oštećen link treba
    // da dobije istu poruku kao istekao, ne tehničku grešku o parsiranju.
    [Required]
    [MaxLength(64)]
    public string UserId { get; set; } = string.Empty;

    // Tokeni zaštite podataka imaju nekoliko stotina znakova; granica sprečava da neograničen tekst
    // putuje kroz dekodiranje.
    [Required]
    [MaxLength(2048)]
    public string Token { get; set; } = string.Empty;
}
