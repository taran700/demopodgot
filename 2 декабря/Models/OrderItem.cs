namespace ChudoObuv.Models
{
    public class OrderItem { public int ProductId { get; set; } public string Product { get; set; } public int Size { get; set; } public int Quantity { get; set; } public decimal UnitPrice { get; set; } public decimal Sum { get { return Quantity * UnitPrice; } } }
}