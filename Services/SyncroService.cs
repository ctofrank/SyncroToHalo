using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using SyncroToHalo.Interfaces;
using SyncroToHalo.Models;
using SyncroToHalo.Models.SyncroModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace SyncroToHalo.Services
{
    internal class SyncroService : ISyncroService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _baseUrl;

        public SyncroService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _apiKey = configuration["SyncroApiKey"] ?? throw new ArgumentNullException(nameof(configuration), "SyncroApiKey missing.");
            _baseUrl = configuration["SyncroBaseUrl"] ?? throw new ArgumentNullException(nameof(configuration), "SyncroBaseUrl missing.");
        }
        public async Task<SyncroTicketWithAttachments> GetTicketWithAttachmentsByIdAsync(int ticketId, ILogger log)
        {
            var url = $"{_baseUrl}/api/v1/tickets/{ticketId}";

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("Authorization", $"Bearer {_apiKey}");

            var response = await _httpClient.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            var ticketResponse = JsonConvert.DeserializeObject<SyncroTicketResponse>(responseBody);

            if (ticketResponse == null || ticketResponse.ticket == null)
            {
                log.LogError($"Failed to fetch Syncro ticket with ID {ticketId}. Response: {responseBody}");
                return null;
            }

            log.LogInformation("Fetched ticket response from Syncro API.");

            // Download attachments for the ticket, if any
            var attachments = await DownloadAttachmentsAsync(ticketResponse.ticket, log);
            if (attachments == null || !attachments.Any())
            {
                log.LogWarning($"No attachments found for Syncro ticket ID {ticketId}.");
            }
            else
            {
                log.LogInformation($"Downloaded {attachments.Count} attachment(s) for Syncro ticket ID {ticketId}.");
            }

            var syncroTicketWithAttachments = new SyncroTicketWithAttachments
            {
                Ticket = ticketResponse.ticket,
                FileAttachments = attachments
            };

            return syncroTicketWithAttachments;
        }

        public async Task RemoveAssignedContactAsync(int ticketId, ILogger log)
        {
            var payload = new { contact_id = (int?)null };

            var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            var response = await _httpClient.PutAsync($"{_baseUrl}/api/v1/tickets/{ticketId}", content);
            response.EnsureSuccessStatusCode();
            log.LogInformation($"Removed assigned contact from Syncro ticket ID {ticketId}.");
        }

        public async Task AddPrivateNoteAsync(int ticketId, string note, ILogger log)
        {
            var payload = new { 
                subject = "SyncroToHalo API",
                body = note,
                hidden = true,
                do_not_email = true
            };

            var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            var response = await _httpClient.PostAsync($"{_baseUrl}/api/v1/tickets/{ticketId}/comment", content);
            response.EnsureSuccessStatusCode();
            log.LogInformation($"Added private note to Syncro ticket ID {ticketId}.");
        }

        public async Task ResolveTicketAsync(int ticketId, ILogger log)
        {
            var payload = new { status = "Resolved" };

            var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            var response = await _httpClient.PutAsync($"{_baseUrl}/api/v1/tickets/{ticketId}", content);
            response.EnsureSuccessStatusCode();
            log.LogInformation($"Marked Syncro ticket ID {ticketId} as resolved.");
        }

        private async Task<List<FileAttachment>> DownloadAttachmentsAsync(SyncroTicket ticket, ILogger log)
        {
            var attachments = new List<FileAttachment>();

            if (ticket?.attachments != null)
            {
                foreach (var attachment in ticket.attachments)
                {
                    string url = attachment.file.url;
                    string fileName = attachment.file_name ?? "attachment";

                    if (string.IsNullOrEmpty(url))
                        continue;

                    try
                    {
                        var fileBytes = await _httpClient.GetByteArrayAsync(url);
                        attachments.Add(new FileAttachment
                            {
                                FileName = fileName,
                                FileBytes = fileBytes
                        });
                        log.LogInformation($"Downloaded attachment: {fileName}");
                    }
                    catch (Exception ex)
                    {
                        log.LogError($"Failed to download {fileName} from {url}: {ex.Message}");
                    }
                }
            }
            log.LogInformation($"Total attachments downloaded: {attachments.Count}");
            return attachments;
        }
    }
}
