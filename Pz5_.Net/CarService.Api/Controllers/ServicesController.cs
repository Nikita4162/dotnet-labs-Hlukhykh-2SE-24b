using CarService.Api.Dtos;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/services")]
public class ServicesController : ControllerBase
{
    private readonly AppDbContext _db;

    public ServicesController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<ServiceDto>>> GetAll(CancellationToken ct)
    {
        var services = await _db.Services
            .OrderBy(s => s.Code)
            .ToListAsync(ct);

        return services.Select(s => s.ToDto()).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ServiceDto>> GetById(int id, CancellationToken ct)
    {
        var service = await _db.Services.FindAsync([id], ct);
        return service is null ? NotFound() : service.ToDto();
    }

    [HttpGet("by-code/{code}")]
    public async Task<ActionResult<ServiceDto>> GetByCode(string code, CancellationToken ct)
    {
        string normalizedCode = code.Trim();

        var service = await _db.Services
            .FirstOrDefaultAsync(s => s.Code == normalizedCode, ct);

        return service is null ? NotFound() : service.ToDto();
    }

    [HttpPost]
    public async Task<ActionResult<ServiceDto>> Create(SaveServiceDto dto, CancellationToken ct)
    {
        string code = dto.Code.Trim();

        if (await _db.Services.AnyAsync(s => s.Code == code, ct))
        {
            return Conflict($"Послуга з кодом «{code}» уже існує.");
        }

        var service = new Service
        {
            ServiceCategoryId = dto.ServiceCategoryId,
            Code = code,
            Name = dto.Name.Trim(),
            Price = dto.Price,
            NormHours = dto.NormHours
        };

        _db.Services.Add(service);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = service.Id }, service.ToDto());
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SaveServiceDto dto, CancellationToken ct)
    {
        var service = await _db.Services.FindAsync([id], ct);
        if (service is null)
        {
            return NotFound();
        }

        string code = dto.Code.Trim();

        if (await _db.Services.AnyAsync(s => s.Code == code && s.Id != id, ct))
        {
            return Conflict($"Послуга з кодом «{code}» уже існує.");
        }

        service.ServiceCategoryId = dto.ServiceCategoryId;
        service.Code = code;
        service.Name = dto.Name.Trim();
        service.Price = dto.Price;
        service.NormHours = dto.NormHours;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var service = await _db.Services.FindAsync([id], ct);
        if (service is null)
        {
            return NotFound();
        }

        _db.Services.Remove(service);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}