using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using MyApi.Models;

namespace MyApi.Hubs;

public class PaymentHub : Hub
{
    public async Task JoinOrderGroup(string posOrderId)
    {
        if (!string.IsNullOrWhiteSpace(posOrderId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Order_{posOrderId}");
        }
    }

    public async Task LeaveOrderGroup(string posOrderId)
    {
        if (!string.IsNullOrWhiteSpace(posOrderId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Order_{posOrderId}");
        }
    }

    public async Task JoinTableGroup(string tableNumber)
    {
        if (!string.IsNullOrWhiteSpace(tableNumber))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Table_{tableNumber}");
        }
    }
}
