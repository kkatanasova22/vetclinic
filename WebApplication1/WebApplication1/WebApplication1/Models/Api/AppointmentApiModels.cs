using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Api;

public sealed record ApiPage<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

public sealed record AppointmentApiResponse(
    int Id,
    int PetId,
    string PetName,
    int VeterinarianId,
    string VeterinarianName,
    DateTime AppointmentDate,
    string? Diagnosis,
    string Status);

public sealed class AppointmentApiRequest
{
    [Range(1, int.MaxValue)]
    public int PetId { get; set; }

    [Range(1, int.MaxValue)]
    public int VeterinarianId { get; set; }

    [Required]
    public DateTime? AppointmentDate { get; set; }

    [StringLength(255)]
    public string? Diagnosis { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = "Confirmed";
}
