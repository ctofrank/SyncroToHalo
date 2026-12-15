using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using SyncroToHalo.Handlers;
using SyncroToHalo.Interfaces;
using SyncroToHalo.Models.SyncroModels;
using System;
using System.IO;
using System.Threading.Tasks;

namespace SyncroToHalo
{
    public class SyncroWebhook
    {
        private readonly ISyncroService _syncroService;
        private readonly IHaloService _haloService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SyncroWebhook> _log;

        public SyncroWebhook(ISyncroService syncroService, IHaloService haloService, IConfiguration configuration, ILogger<SyncroWebhook> log)
        {
            _syncroService = syncroService ?? throw new ArgumentNullException(nameof(syncroService), "Syncro service cannot be null.");
            _haloService = haloService ?? throw new ArgumentNullException(nameof(haloService), "Halo service cannot be null.");
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration), "Configuration cannot be null.");
            _log = log ?? throw new ArgumentNullException(nameof(log), "Logger cannot be null.");
        }


        [Function("SyncroWebhook")]
        public async Task<IActionResult> Run(
            [HttpTrigger(AuthorizationLevel.Function, "post", Route = null)] HttpRequest req
        )
        {
            var log = _log;
            log.LogInformation("Syncro Webhook triggered.");

            // Read incoming payload from webhook
            string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
            var syncroWebhookPayload = JsonConvert.DeserializeObject<SyncroWebhookPayload>(requestBody);

            if (syncroWebhookPayload == null || syncroWebhookPayload.attributes?.id == 0)
            {
                log.LogWarning("Invalid payload � missing ticket ID.");
                return new BadRequestObjectResult("Invalid payload.");
            }

            // Handle the ticket copy process
            var ticketCopyHandler = new HaloTicketCopyHandler(_syncroService, _haloService, _configuration);
            var haloTicketId = await ticketCopyHandler.CopyTicketToHaloAsync(syncroWebhookPayload.attributes.id, log);
            if (haloTicketId == 0)
            {
                log.LogError($"Failed to copy ticket number {syncroWebhookPayload.attributes.number} (id {syncroWebhookPayload.attributes.id}) to Halo. Aborting Syncro close process.");
                return new StatusCodeResult(500);
            }

            // Handle the Syncro close ticket process
            var syncroTicketCloseHandler = new SyncroTicketCloseHandler(_syncroService, _configuration);            
            await syncroTicketCloseHandler.CloseTicketAsync(syncroWebhookPayload.attributes.id, haloTicketId, log);

            string responseMessage = $"Syncro ticket id {syncroWebhookPayload.attributes.id} (ticket number {syncroWebhookPayload.attributes.number}) processed.";
            return new OkObjectResult(responseMessage);
        }
    }
}
