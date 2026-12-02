using System;
namespace ChudoObuv.Models
{
    public class Order { public int Id { get; set; } public DateTime OrderDate { get; set; } public int UserId { get; set; } public string Customer { get; set; } public decimal Total { get; set; } }
}