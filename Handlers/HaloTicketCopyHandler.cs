using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SyncroToHalo.Helpers;
using SyncroToHalo.Interfaces;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SyncroToHalo.Handlers
{
    public class HaloTicketCopyHandler
    {
        private readonly ISyncroService _syncroService;
        private readonly IHaloService _haloService;
        private readonly string _syncroBaseUrl;

        public HaloTicketCopyHandler(ISyncroService syncroService, IHaloService haloService, IConfiguration configuration)
        {
            _syncroService = syncroService ?? throw new ArgumentNullException(nameof(syncroService), "Syncro service cannot be null.");
            _haloService = haloService ?? throw new ArgumentNullException(nameof(haloService), "Halo service cannot be null.");
            _syncroBaseUrl = configuration["SyncroBaseUrl"] ?? throw new InvalidOperationException("The required configuration key 'SyncroBaseUrl' is missing.");
        }

        public async Task<int> CopyTicketToHaloAsync(int ticketId, ILogger log)
        {
            if (ticketId <= 0)
            {
                log.LogError("Invalid ticket ID provided for copying to Halo.");
                throw new ArgumentException("Ticket ID must be greater than zero.", nameof(ticketId));
            }
            log.LogInformation($"Starting copy of Syncro ticket ID {ticketId} to Halo.");

            // Fetch the ticket from Syncro with attachments
            var syncroTicketWithAttachments = await _syncroService.GetTicketWithAttachmentsByIdAsync(ticketId, log);
            if (syncroTicketWithAttachments == null || syncroTicketWithAttachments.Ticket == null)
            {
                log.LogError($"Failed to fetch Syncro ticket with ID {ticketId}.");
                return 0;
            }

            // Format ticket into html for Halo
            var haloCreateTicketRequest = HaloTicketFormatter.FormatTicketToHtml(syncroTicketWithAttachments.Ticket, _syncroBaseUrl, log);
            haloCreateTicketRequest.ClientId = await _haloService.GetHaloClientIdByNameAsync(syncroTicketWithAttachments.Ticket.customer.business_name, log);

            // Associate attachments with the Halo ticket request
            haloCreateTicketRequest.FileAttachments = syncroTicketWithAttachments.FileAttachments;

            // Process and copy the ticket to Halo
            int haloTicketId = await _haloService.CreateTicketAsync(haloCreateTicketRequest, log);

            // Upload Attachments to Halo if any exist
            if (haloCreateTicketRequest.FileAttachments == null || !haloCreateTicketRequest.FileAttachments.Any())
            {
                log.LogInformation($"No attachments to upload for Syncro ticket ID {ticketId}.");
            }
            else
            {
                foreach (var attachment in haloCreateTicketRequest.FileAttachments)
                {
                    int attachmentId = await _haloService.UploadAttachmentAsync(attachment.FileName, attachment.FileBytes, log);
                    await _haloService.AssociateAttachmentWithTicketAsync(attachmentId, haloTicketId, log);
                }
            }

            log.LogInformation($"Successfully copied Syncro ticket ID {ticketId} to Halo ticket number {haloTicketId}.");
            return haloTicketId;
        }
    }
}
