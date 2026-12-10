using System.ComponentModel.DataAnnotations;

namespace InventoryMvcApp.Models;

public class BorrowRecord
{
    public int Id { get; set; }

    [Display(Name = "Borrower")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a borrower.")]
    public int BorrowerId { get; set; }
    public Borrower? Borrower { get; set; }

    [Display(Name = "Equipment")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select an equipment item.")]
    public int EquipmentId { get; set; }
    public Equipment? Equipment { get; set; }

    [Range(1, 500, ErrorMessage = "Quantity must be between 1 and 500.")]
    public int Quantity { get; set; } = 1;

    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    [Display(Name = "Borrow Date")]
    public DateTime BorrowDate { get; set; } = DateTime.Today;

    [Display(Name = "Returned")]
    public bool IsReturned { get; set; }
}
