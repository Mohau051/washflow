using System.ComponentModel.DataAnnotations;

namespace WashFlow.Models;

public class Vehicle
{
    public int Id { get; set; }
    [MaxLength(450)] public string MemberId { get; set; } = "";
    [Required, MaxLength(60)] public string Car { get; set; } = "";
    [Required, RegularExpression(@"[a-zA-Z0-9 -]{2,16}")] public string Plate { get; set; } = "";
    [Required, RegularExpression(@"\+?[0-9]{9,15}")] public string Phone { get; set; } = "";
    public static string Normalize(string plate) => plate.Replace(" ", "").Replace("-", "").ToUpperInvariant();
}
