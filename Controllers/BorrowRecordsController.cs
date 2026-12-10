using InventoryMvcApp.Data;
using InventoryMvcApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InventoryMvcApp.Controllers;

public class BorrowRecordsController : Controller
{
    private readonly InventoryDbContext _context;

    public BorrowRecordsController(InventoryDbContext context) => _context = context;

    private async Task LoadDropdownsAsync(int? borrowerId = null, int? equipmentId = null)
    {
        var borrowers = await _context.Borrowers.OrderBy(b => b.FullName).ToListAsync();
        ViewBag.BorrowerId = new SelectList(
            borrowers.Select(b => new { b.Id, Label = $"{b.FullName} ({b.IdNumber})" }),
            "Id", "Label", borrowerId);

        // All equipment is listed (even under repair) so the validation rule can be demonstrated.
        var equipments = await _context.Equipments.OrderBy(e => e.AssetTag).ToListAsync();
        ViewBag.EquipmentId = new SelectList(
            equipments.Select(e => new
            {
                e.Id,
                Label = $"{e.AssetTag} - {e.ItemName} (Available: {e.AvailableStock}){(e.IsOperational ? "" : " [UNDER REPAIR]")}"
            }),
            "Id", "Label", equipmentId);
    }

    // READ (+ optional status filter)
    public async Task<IActionResult> Index(string? status)
    {
        var query = _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .AsQueryable();

        if (status == "borrowed") query = query.Where(r => !r.IsReturned);
        else if (status == "returned") query = query.Where(r => r.IsReturned);

        var records = await query
            .OrderByDescending(r => r.BorrowDate)
            .ThenByDescending(r => r.Id)
            .ToListAsync();

        ViewBag.Status = status;
        return View(records);
    }

    // CREATE (borrow)
    public async Task<IActionResult> Create()
    {
        await LoadDropdownsAsync();
        return View(new BorrowRecord());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BorrowRecord record)
    {
        Equipment? equipment = null;

        if (record.EquipmentId > 0)
        {
            equipment = await _context.Equipments.FindAsync(record.EquipmentId);
            if (equipment == null)
            {
                ModelState.AddModelError(nameof(BorrowRecord.EquipmentId), "Selected equipment does not exist.");
            }
        }

        if (record.BorrowerId > 0 && !await _context.Borrowers.AnyAsync(b => b.Id == record.BorrowerId))
        {
            ModelState.AddModelError(nameof(BorrowRecord.BorrowerId), "Selected borrower does not exist.");
        }

        if (equipment != null)
        {
            // Business rule 1: block borrowing when the item is under repair
            if (!equipment.IsOperational)
            {
                ModelState.AddModelError(nameof(BorrowRecord.EquipmentId),
                    $"'{equipment.ItemName}' ({equipment.AssetTag}) is under repair and cannot be borrowed.");
            }
            // Business rule 1b: block borrowing when stock is insufficient
            else if (record.Quantity > equipment.AvailableStock)
            {
                ModelState.AddModelError(nameof(BorrowRecord.Quantity),
                    $"Insufficient stock: you requested {record.Quantity} but only {equipment.AvailableStock} of '{equipment.ItemName}' is available.");
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadDropdownsAsync(record.BorrowerId, record.EquipmentId);
            return View(record);
        }

        // Business rule 2: deduct stock automatically on borrow
        equipment!.AvailableStock -= record.Quantity;
        record.IsReturned = false;

        _context.BorrowRecords.Add(record);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Borrowed {record.Quantity} x '{equipment.ItemName}'. Remaining available stock: {equipment.AvailableStock}.";
        return RedirectToAction(nameof(Index));
    }

    // RETURN ITEM (restores stock)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (record == null) return NotFound();

        if (record.IsReturned)
        {
            TempData["Error"] = "This item was already returned.";
            return RedirectToAction(nameof(Index));
        }

        record.IsReturned = true;
        if (record.Equipment != null)
        {
            record.Equipment.AvailableStock = Math.Min(
                record.Equipment.TotalQuantity,
                record.Equipment.AvailableStock + record.Quantity);
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = $"Returned {record.Quantity} x '{record.Equipment?.ItemName}'. Available stock is now {record.Equipment?.AvailableStock}.";
        return RedirectToAction(nameof(Index));
    }

    // UPDATE (quantity and borrow date only; borrower/equipment are fixed)
    public async Task<IActionResult> Edit(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        return record == null ? NotFound() : View(record);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, int quantity, DateTime borrowDate)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (record == null) return NotFound();

        if (quantity < 1 || quantity > 500)
        {
            ModelState.AddModelError(nameof(BorrowRecord.Quantity), "Quantity must be between 1 and 500.");
        }
        else if (record.IsReturned)
        {
            if (quantity != record.Quantity)
            {
                ModelState.AddModelError(nameof(BorrowRecord.Quantity), "The quantity of a returned record cannot be changed.");
            }
        }
        else if (record.Equipment != null)
        {
            var delta = quantity - record.Quantity;
            if (delta > record.Equipment.AvailableStock)
            {
                ModelState.AddModelError(nameof(BorrowRecord.Quantity),
                    $"Insufficient stock: only {record.Equipment.AvailableStock} more unit(s) are available.");
            }
        }

        if (!ModelState.IsValid)
        {
            // Show what the user typed (not saved).
            record.Quantity = quantity;
            record.BorrowDate = borrowDate;
            return View(record);
        }

        if (!record.IsReturned && record.Equipment != null)
        {
            record.Equipment.AvailableStock -= (quantity - record.Quantity);
        }
        record.Quantity = quantity;
        record.BorrowDate = borrowDate;

        await _context.SaveChangesAsync();
        TempData["Success"] = "Borrow record was updated.";
        return RedirectToAction(nameof(Index));
    }

    // DELETE
    public async Task<IActionResult> Delete(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        return record == null ? NotFound() : View(record);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (record == null) return RedirectToAction(nameof(Index));

        // Deleting an active (unreturned) record gives the stock back.
        if (!record.IsReturned && record.Equipment != null)
        {
            record.Equipment.AvailableStock = Math.Min(
                record.Equipment.TotalQuantity,
                record.Equipment.AvailableStock + record.Quantity);
        }

        _context.BorrowRecords.Remove(record);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Borrow record was deleted.";
        return RedirectToAction(nameof(Index));
    }
}
