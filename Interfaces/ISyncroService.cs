using Microsoft.Extensions.Logging;
using SyncroToHalo.Models.SyncroModels;
using System.Threading.Tasks;

namespace SyncroToHalo.Interfaces
{
    public interface ISyncroService
    {
        Task<SyncroTicketWithAttachments> GetTicketWithAttachmentsByIdAsync(int ticketId, ILogger log);
        Task RemoveAssignedContactAsync(int ticketId, ILogger log);
        Task AddPrivateNoteAsync(int ticketId, string note, ILogger log);
        Task ResolveTicketAsync(int ticketId, ILogger log);
    }
}
