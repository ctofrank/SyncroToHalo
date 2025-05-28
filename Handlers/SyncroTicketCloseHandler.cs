using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SyncroToHalo.Interfaces;
using System;
using System.Threading.Tasks;

namespace SyncroToHalo.Handlers
{
    public class SyncroTicketCloseHandler
    {
        private readonly ISyncroService _syncroService;
        private readonly string _haloBaseUrl;

        public SyncroTicketCloseHandler(ISyncroService syncroService, IConfiguration configuration)
        {
            _syncroService = syncroService ?? throw new ArgumentNullException(nameof(syncroService), "Syncro service cannot be null.");
            _haloBaseUrl = configuration["HaloBaseUrl"] ?? throw new InvalidOperationException("The required configuration key 'HaloBaseUrl' is missing.");
        }

        public async Task CloseTicketAsync(int syncroTicketId, int haloTicketId, ILogger log)
        {
            log.LogInformation($"Starting close process for Syncro ticket {syncroTicketId} (Halo ticket {haloTicketId}).");
            string syncroTicketPrivateNote = $"Closed via SyncroToHalo Sync API and moved to Halo ticket.<br>Halo Ticket URL: " +
                $"<a href=\"{_haloBaseUrl}/tickets?id={haloTicketId}\">{_haloBaseUrl}/tickets?id={haloTicketId}</a>";
            
            await _syncroService.RemoveAssignedContactAsync(syncroTicketId, log);
            log.LogInformation("Removed assigned contact.");

            await _syncroService.AddPrivateNoteAsync(syncroTicketId, syncroTicketPrivateNote, log);
            log.LogInformation("Added private note to Syncro ticket.");

            await _syncroService.ResolveTicketAsync(syncroTicketId, log);
            log.LogInformation("Marked Syncro ticket as resolved.");

            log.LogInformation($"Successfully closed Syncro ticket id: {syncroTicketId}.");
        }

        
    }
}
