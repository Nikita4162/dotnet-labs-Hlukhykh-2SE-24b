using CarService.Api.Dtos;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/service-categories")]
public class ServiceCategoriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public ServiceCategoriesController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<ServiceCategoryDto>>> GetAll(CancellationToken ct)
    {
        var categories = await _db.ServiceCategories
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        return categories.Select(c => c.ToDto()).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ServiceCategoryDto>> GetById(int id, CancellationToken ct)
    {
        var category = await _db.ServiceCategories.FindAsync([id], ct);
        return category is null ? NotFound() : category.ToDto();
    }

    [HttpGet("{id:int}/services")]
    public async Task<ActionResult<List<ServiceDto>>> GetServices(int id, CancellationToken ct)
    {
        if (!await _db.ServiceCategories.AnyAsync(c => c.Id == id, ct))
        {
            return NotFound();
        }

        var services = await _db.Services
            .Where(s => s.ServiceCategoryId == id)
            .OrderBy(s => s.Code)
            .ToListAsync(ct);

        return services.Select(s => s.ToDto()).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<ServiceCategoryDto>> Create(SaveServiceCategoryDto dto, CancellationToken ct)
    {
        string name = dto.Name.Trim();

        if (await _db.ServiceCategories.AnyAsync(c => c.Name == name, ct))
        {
            return Conflict($"Категорія з назвою «{name}» уже існує.");
        }

        var category = new ServiceCategory
        {
            Name = name,
            Description = dto.Description?.Trim()
        };

        _db.ServiceCategories.Add(category);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = category.Id }, category.ToDto());
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SaveServiceCategoryDto dto, CancellationToken ct)
    {
        var category = await _db.ServiceCategories.FindAsync([id], ct);
        if (category is null)
        {
            return NotFound();
        }

        string name = dto.Name.Trim();

        if (await _db.ServiceCategories.AnyAsync(c => c.Name == name && c.Id != id, ct))
        {
            return Conflict($"Категорія з назвою «{name}» уже існує.");
        }

        category.Name = name;
        category.Description = dto.Description?.Trim();

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var category = await _db.ServiceCategories.FindAsync([id], ct);
        if (category is null)
        {
            return NotFound();
        }

        _db.ServiceCategories.Remove(category);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}