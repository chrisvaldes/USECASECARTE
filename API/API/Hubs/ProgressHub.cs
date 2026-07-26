using Microsoft.AspNetCore.SignalR;

namespace API.Hubs
{
    public class ProgressHub : Hub
    {
        public async Task JoinProcessingGroup(string processingId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, processingId);
        }

        public async Task LeaveProcessingGroup(string processingId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, processingId);
        }

        public override async Task OnConnectedAsync()
        {
            Console.WriteLine($"✅ Client connecté au ProgressHub: {Context.ConnectionId}");
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            Console.WriteLine($"❌ Client déconnecté du ProgressHub: {Context.ConnectionId}");
            await base.OnDisconnectedAsync(exception);
        }
    }
}

