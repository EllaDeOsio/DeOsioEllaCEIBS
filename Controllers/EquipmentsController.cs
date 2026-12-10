using InventoryMvcApp.Data;
using InventoryMvcApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InventoryMvcApp.Controllers;

public class EquipmentsController : Controller
{
    private readonly InventoryDbContext _context;

    public EquipmentsController(InventoryDbContext context) => _context = context;

    private async Task LoadCategoriesAsync(int? selectedId = null)
    {
        var categories = await _context.Categories.OrderBy(c => c.Name).ToListAsync();
        ViewBag.CategoryId = new SelectList(categories, "Id", "Name", selectedId);
    }

    // READ + SEARCH/FILTER (server-side, LINQ)
    public async Task<IActionResult> Index(string? searchString, int? categoryId)
    {
        var query = _context.Equipments
            .Include(e => e.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchString))
        {
            var term = searchString.Trim();
            query = query.Where(e => e.ItemName.Contains(term) || e.AssetTag.Contains(term));
        }

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(e => e.CategoryId == categoryId.Value);
        }

        var items = await query.OrderBy(e => e.AssetTag).ToListAsync();

        await LoadCategoriesAsync(categoryId);
        ViewBag.SearchString = searchString;
        ViewBag.SelectedCategoryId = categoryId;
        return View(items);
    }

    // READ (details)
    public async Task<IActionResult> Details(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .Include(e => e.BorrowRecords).ThenInclude(r => r.Borrower)
            .FirstOrDefaultAsync(e => e.Id == id);
        return equipment == null ? NotFound() : View(equipment);
    }

    // CREATE
    public async Task<IActionResult> Create()
    {
        await LoadCategoriesAsync();
        return View(new Equipment());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Equipment equipment)
    {
        if (await _context.Equipments.AnyAsync(e => e.AssetTag == equipment.AssetTag))
        {
            ModelState.AddModelError(nameof(Equipment.AssetTag), "This asset tag is already in use.");
        }
        if (equipment.CategoryId > 0 && !await _context.Categories.AnyAsync(c => c.Id == equipment.CategoryId))
        {
            ModelState.AddModelError(nameof(Equipment.CategoryId), "Selected category does not exist.");
        }

        // A brand-new item starts with every unit available.
        equipment.AvailableStock = equipment.TotalQuantity;
        ModelState.Remove(nameof(Equipment.AvailableStock));

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync(equipment.CategoryId);
            return View(equipment);
        }

        _context.Equipments.Add(equipment);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Equipment '{equipment.ItemName}' ({equipment.AssetTag}) was added.";
        return RedirectToAction(nameof(Index));
    }

    // UPDATE
    public async Task<IActionResult> Edit(int id)
    {
        var equipment = await _context.Equipments.FindAsync(id);
        if (equipment == null) return NotFound();
        await LoadCategoriesAsync(equipment.CategoryId);
        return View(equipment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Equipment equipment)
    {
        if (id != equipment.Id) return BadRequest();

        if (await _context.Equipments.AnyAsync(e => e.AssetTag == equipment.AssetTag && e.Id != equipment.Id))
        {
            ModelState.AddModelError(nameof(Equipment.AssetTag), "This asset tag is already in use.");
        }
        if (equipment.AvailableStock > equipment.TotalQuantity)
        {
            ModelState.AddModelError(nameof(Equipment.AvailableStock), "Available stock cannot exceed total quantity.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync(equipment.CategoryId);
            return View(equipment);
        }

        _context.Equipments.Update(equipment);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Equipment '{equipment.ItemName}' was updated.";
        return RedirectToAction(nameof(Index));
    }

    // DELETE
    public async Task<IActionResult> Delete(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .Include(e => e.BorrowRecords)
            .FirstOrDefaultAsync(e => e.Id == id);
        return equipment == null ? NotFound() : View(equipment);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.BorrowRecords)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (equipment == null) return RedirectToAction(nameof(Index));

        if (equipment.BorrowRecords.Any())
        {
            TempData["Error"] = $"Cannot delete '{equipment.ItemName}' because it has {equipment.BorrowRecords.Count} borrow record(s).";
            return RedirectToAction(nameof(Index));
        }

        _context.Equipments.Remove(equipment);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Equipment '{equipment.ItemName}' was deleted.";
        return RedirectToAction(nameof(Index));
    }
}
