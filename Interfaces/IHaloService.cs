using Microsoft.Extensions.Logging;
using SyncroToHalo.Models.HaloModels;
using System.Threading.Tasks;

namespace SyncroToHalo.Interfaces
{
    public interface IHaloService
    {
        Task<int> GetHaloClientIdByNameAsync(string businessName, ILogger log);
        Task<int> CreateTicketAsync(HaloCreateTicketRequest haloTicketRequest, ILogger log);
        Task<int> UploadAttachmentAsync(string fileName, byte[] fileBytes, ILogger log);
        Task AssociateAttachmentWithTicketAsync(int attachmentId, int ticketId, ILogger log);
    }
}
