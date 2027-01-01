using System;
using System.Collections.Generic;

namespace MyApi.Models;

public class KitchenOrder
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string TableNumber { get; set; } = "Counter";
    public string Source { get; set; } = "Web Menu"; // "Web Menu" or "POS"
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = "Pending"; // "Pending", "Preparing", "Ready", "Completed"
    public int Priority { get; set; } = 1; // 1 = Urgent / 1st Priority, 2 = Normal
    public string ItemsJson { get; set; } = "[]";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedCookingAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class KitchenOrderItem
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string? Notes { get; set; }
    public bool IsDone { get; set; } = false;
}

public class CreateKitchenOrderRequest
{
    public string? OrderNumber { get; set; }
    public string TableNumber { get; set; } = "Counter";
    public string? Source { get; set; } = "POS";
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? Notes { get; set; }
    public int Priority { get; set; } = 1;
    public List<KitchenOrderItem> Items { get; set; } = new();
}

public class UpdateKitchenStatusRequest
{
    public string Status { get; set; } = "Preparing"; // "Pending", "Preparing", "Ready", "Completed"
}

public class SetPriorityRequest
{
    public int Priority { get; set; } = 1;
}
