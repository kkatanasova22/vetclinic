using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Models.Api;

namespace WebApplication1.Controllers.Api;

[ApiController]
[Route("api/v1/appointments")]
[Produces("application/json")]
[Authorize(Roles = "Admin,Receptionist,Veterinarian,Client")]
public sealed class AppointmentsApiController : ControllerBase
{
    private static readonly string[] StatusOptions = ["Confirmed", "In progress", "Completed", "Cancelled"];
    private readonly VetClinicDbContext _context;

    public AppointmentsApiController(VetClinicDbContext context) => _context = context;

    // Връща JSON с филтриране и странициране, като клиентът вижда само своите часове.
    [HttpGet]
    public async Task<ActionResult<ApiPage<AppointmentApiResponse>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(status) && !StatusOptions.Contains(status, StringComparer.Ordinal))
        {
            return BadRequest(Problem("Choose a valid appointment status."));
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var appointments = ScopeToCurrentClient(_context.Appointments.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(status))
        {
            appointments = appointments.Where(appointment => appointment.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            appointments = appointments.Where(appointment => appointment.Pet!.Name.Contains(term)
                || (appointment.Diagnosis != null && appointment.Diagnosis.Contains(term))
                || appointment.Veterinarian!.LastName.Contains(term));
        }

        var totalCount = await appointments.CountAsync(cancellationToken);
        var items = await Project(appointments)
            .OrderBy(item => item.AppointmentDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new ApiPage<AppointmentApiResponse>(items, totalCount, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentApiResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var appointment = ScopeToCurrentClient(_context.Appointments.AsNoTracking());
        var result = await Project(appointment).FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Receptionist,Client")]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult<AppointmentApiResponse>> Create(
        AppointmentApiRequest request,
        CancellationToken cancellationToken)
    {
        var pet = await _context.Pets.Include(item => item.Owner)
            .FirstOrDefaultAsync(item => item.PetId == request.PetId, cancellationToken);
        if (pet is null)
        {
            return BadRequest(Problem("Choose an existing pet."));
        }

        if (User.IsInRole("Client"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (pet.Owner?.ClientProfile?.UserId != userId)
            {
                return Forbid();
            }
        }

        if (!await _context.Veterinarians.AnyAsync(item => item.VeterinarianId == request.VeterinarianId, cancellationToken))
        {
            return BadRequest(Problem("Choose an existing veterinarian."));
        }

        var status = User.IsInRole("Client") ? "Confirmed" : request.Status.Trim();
        if (!StatusOptions.Contains(status, StringComparer.Ordinal))
        {
            return BadRequest(Problem("Choose a valid appointment status."));
        }

        var appointment = new Appointment
        {
            PetId = request.PetId,
            VeterinarianId = request.VeterinarianId,
            AppointmentDate = request.AppointmentDate!.Value,
            Diagnosis = request.Diagnosis?.Trim(),
            Status = status
        };

        // Записът се потвърждава едва след успешното записване на часа.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            _context.Appointments.Add(appointment);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }

        var response = await Project(_context.Appointments.AsNoTracking())
            .SingleAsync(item => item.Id == appointment.AppointmentId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = appointment.AppointmentId }, response);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Receptionist")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, AppointmentApiRequest request, CancellationToken cancellationToken)
    {
        if (!StatusOptions.Contains(request.Status.Trim(), StringComparer.Ordinal))
        {
            return BadRequest(Problem("Choose a valid appointment status."));
        }

        var appointment = await _context.Appointments.FindAsync([id], cancellationToken);
        if (appointment is null)
        {
            return NotFound();
        }

        var petExists = await _context.Pets.AnyAsync(item => item.PetId == request.PetId, cancellationToken);
        var veterinarianExists = await _context.Veterinarians.AnyAsync(
            item => item.VeterinarianId == request.VeterinarianId, cancellationToken);
        if (!petExists || !veterinarianExists)
        {
            return BadRequest(Problem("Choose an existing pet and veterinarian."));
        }

        appointment.PetId = request.PetId;
        appointment.VeterinarianId = request.VeterinarianId;
        appointment.AppointmentDate = request.AppointmentDate!.Value;
        appointment.Diagnosis = request.Diagnosis?.Trim();
        appointment.Status = request.Status.Trim();

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Receptionist")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var appointment = await _context.Appointments.FindAsync([id], cancellationToken);
        if (appointment is null)
        {
            return NotFound();
        }

        if (await _context.Treatments.AnyAsync(item => item.AppointmentId == id, cancellationToken)
            || await _context.ClinicFiles.AnyAsync(item => item.AppointmentId == id, cancellationToken))
        {
            return Conflict(Problem("An appointment with treatments or files cannot be deleted.", StatusCodes.Status409Conflict));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            _context.Appointments.Remove(appointment);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }

        return NoContent();
    }

    private IQueryable<Appointment> ScopeToCurrentClient(IQueryable<Appointment> appointments)
    {
        if (!User.IsInRole("Client"))
        {
            return appointments;
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return appointments.Where(appointment => appointment.Pet!.Owner!.ClientProfile!.UserId == userId);
    }

    private static IQueryable<AppointmentApiResponse> Project(IQueryable<Appointment> appointments)
    {
        return appointments.Select(appointment => new AppointmentApiResponse(
            appointment.AppointmentId,
            appointment.PetId,
            appointment.Pet!.Name,
            appointment.VeterinarianId,
            appointment.Veterinarian!.FirstName + " " + appointment.Veterinarian.LastName,
            appointment.AppointmentDate,
            appointment.Diagnosis,
            appointment.Status));
    }

    private static ProblemDetails Problem(string detail, int status = StatusCodes.Status400BadRequest) => new()
    {
        Status = status,
        Title = "The request could not be completed.",
        Detail = detail
    };
}
