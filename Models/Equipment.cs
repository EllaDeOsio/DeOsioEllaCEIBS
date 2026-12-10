using System.ComponentModel.DataAnnotations;

namespace InventoryMvcApp.Models;

public class Equipment
{
    // 1. Auto-incrementing Primary Key
    public int Id { get; set; }

    // 2.
    [Required(ErrorMessage = "Asset tag is required.")]
    [StringLength(20)]
    [Display(Name = "Asset Tag")]
    public string AssetTag { get; set; } = string.Empty;

    // 3.
    [Required(ErrorMessage = "Item name is required.")]
    [StringLength(100)]
    [Display(Name = "Item Name")]
    public string ItemName { get; set; } = string.Empty;

    // 4.
    [Required(ErrorMessage = "Brand is required.")]
    [StringLength(60)]
    public string Brand { get; set; } = string.Empty;

    // 5. Foreign Key + navigation property (One-to-Many with Category)
    [Display(Name = "Category")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    // 6.
    [Range(0, 500000)]
    [DataType(DataType.Currency)]
    [Display(Name = "Unit Cost (PHP)")]
    public decimal UnitCost { get; set; }

    // 7.
    [Range(1, 500)]
    [Display(Name = "Total Quantity")]
    public int TotalQuantity { get; set; } = 1;

    // 8. Auto-deducted on borrow, restored on return
    [Range(0, 500)]
    [Display(Name = "Available Stock")]
    public int AvailableStock { get; set; }

    // 9.
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    [Display(Name = "Date Acquired")]
    public DateTime DateAcquired { get; set; } = DateTime.Today;

    // 10. true = Operational/Available, false = Under Repair
    [Display(Name = "Operational")]
    public bool IsOperational { get; set; } = true;

    public List<BorrowRecord> BorrowRecords { get; set; } = new();
}
