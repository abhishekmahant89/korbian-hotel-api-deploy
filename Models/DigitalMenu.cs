using System;
using System.Collections.Generic;

namespace MyApi.Models;

public class PlaceTableOrderRequest
{
    public string TableNumber { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? Notes { get; set; }
    public List<PlaceOrderItemDto> Items { get; set; } = new();
}

public class PlaceOrderItemDto
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}

public class OnlineOrderNotificationDto
{
    public string OrderNumber { get; set; } = string.Empty;
    public string TableNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string? Notes { get; set; }
    public decimal TotalAmount { get; set; }
    public List<PlaceOrderItemDto> Items { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class TableLiveBillResponse
{
    public string TableNumber { get; set; } = string.Empty;
    public string Status { get; set; } = "Available";
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public List<PlaceOrderItemDto> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal TaxRate { get; set; } = 5.0m;
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal TotalTax { get; set; }
    public decimal RoundOff { get; set; }
    public decimal GrandTotal { get; set; }
    public bool IsPaid { get; set; }
    public string? UpiPaymentString { get; set; }
    public string? UpiQrBase64 { get; set; }
}
