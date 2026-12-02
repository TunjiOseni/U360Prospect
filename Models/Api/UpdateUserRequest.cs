using System.ComponentModel.DataAnnotations;

namespace U360Prospect.Models.Api;

public sealed class UpdateUserRequest
{
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string DisplayName { get; set; } = string.Empty;


    [Required]
    [StringLength(2, MinimumLength = 2)]
    [RegularExpression("^[A-Za-z]{2}$",
    ErrorMessage = "Country code must be a 2-letter ISO code.")]
    public string CountryCode { get; set; } = string.Empty;
}
