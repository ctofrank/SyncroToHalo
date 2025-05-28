using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SyncroToHalo.Interfaces;
using SyncroToHalo.Models.HaloModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Threading.Tasks;

namespace SyncroToHalo.Services
{
    internal class HaloService : IHaloService
    {
        private readonly HttpClient _httpClient;
        private readonly string _clientId;
        private readonly string _clientSecret;
        private readonly string _baseUrl;
        private string _accessToken;

        public HaloService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _clientId = configuration["HaloClientId"] ?? throw new ArgumentNullException(nameof(configuration), "HaloClientId missing.");
            _clientSecret = configuration["HaloSecret"] ?? throw new ArgumentNullException(nameof(configuration), "HaloSecret missing.");
            _baseUrl = configuration["HaloBaseUrl"] ?? throw new InvalidOperationException("The required configuration key 'HaloBaseUrl' is missing.");
        }

        /// <summary>
        /// Authenticates with the Halo API using client credentials and sets the access token in the HttpClient headers.
        /// </summary>
        /// <returns></returns>
        /// <exception cref="AuthenticationException"></exception>
        private async Task AuthenticateAsync()
        {
            var values = new Dictionary<string, string>
        {
            { "grant_type", "client_credentials" },
            { "client_id", _clientId },
            { "client_secret", _clientSecret },
            { "scope", "all" }
        };

            var content = new FormUrlEncodedContent(values);
            var response = await _httpClient.PostAsync($"{_baseUrl}/auth/token", content);
            var responseString = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new AuthenticationException("Auth failed: " + responseString);

            var token = JObject.Parse(responseString)["access_token"]?.ToString();
            if (string.IsNullOrEmpty(token))
                throw new AuthenticationException("No access token returned from Halo.");

            _accessToken = token;
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }
        /// <summary>
        /// Retrieves the Halo client ID for a given business name by querying the Halo API.
        /// </summary>
        /// <param name="businessName">The name of the business to search for.</param>
        /// <returns>The ID of the matching Halo client.</returns>
        /// <exception cref="Exception">
        /// Thrown when the API call fails.
        /// </exception>
        public async Task<int> GetHaloClientIdByNameAsync(string businessName, ILogger log)
        {
            if (string.IsNullOrEmpty(_accessToken))
                await AuthenticateAsync();

            string encodedName = Uri.EscapeDataString(businessName);

            var url = $"{_baseUrl}/api/client?search={encodedName}";
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException("Failed to search Halo clients: " + await response.Content.ReadAsStringAsync());

            var responseBody = await response.Content.ReadAsStringAsync();
            var haloClientResponse = JsonConvert.DeserializeObject<HaloClientResponse>(responseBody);
            if (haloClientResponse == null)
            {
                log.LogWarning("Failed to deserialize Halo client response for business name: {BusinessName}", businessName);
                return 0;
            }

            if (haloClientResponse.Clients == null || haloClientResponse.Clients.Count == 0)
            {
                log.LogWarning("No clients found in Halo response for business name: {BusinessName}", businessName);
                return 0;
            }

            var matched = haloClientResponse.Clients.FirstOrDefault(c =>
                string.Equals(c.Name, businessName, StringComparison.OrdinalIgnoreCase));
            if (matched == null)
            {
                log.LogWarning("No clients found in Halo response for business name: {BusinessName}", businessName);
                return 0;
           }

            return matched.Id;
        }

        public async Task<int> CreateTicketAsync(HaloCreateTicketRequest haloTicketRequest, ILogger log)
        {
            if (string.IsNullOrEmpty(_accessToken))
                await AuthenticateAsync();

            var ticketPayload = new[]
            {
                new
                {
                    summary = haloTicketRequest.Summary,
                    details = haloTicketRequest.Details,
                    client_id = haloTicketRequest.ClientId,
                    category_1 = "Other",
                    impact = 3,
                    urgency = 3
                }
            };

            var json = JsonConvert.SerializeObject(ticketPayload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_baseUrl}/api/tickets", content);
            var responseBody = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Ticket creation failed ({response.StatusCode}): {responseBody}");
            var haloCreateTicketResponse = JsonConvert.DeserializeObject<HaloCreateTicketResponse>(responseBody);

            return haloCreateTicketResponse.Id;
        }

        public async Task<int> UploadAttachmentAsync(string fileName, byte[] fileBytes, ILogger log)
        {
            if (string.IsNullOrEmpty(_accessToken))
                await AuthenticateAsync();

            var url = $"{_baseUrl}/api/attachment";

            // Guess MIME type (default to octet-stream)
            string mimeType = "application/octet-stream";
            if (fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                mimeType = "application/pdf";
            else if (fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
                mimeType = "image/jpeg";
            else if (fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                mimeType = "image/png";

            string base64File = Convert.ToBase64String(fileBytes);
            string dataBase64 = $"data:{mimeType};base64,{base64File}";

            var attachmentObj = new
            {
                filename = fileName,
                data_base64 = dataBase64
            };

            var payload = new[] { attachmentObj };

            var json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Attachment upload failed: {response.StatusCode} {responseBody}");

            var obj = JObject.Parse(responseBody);

            // If the response is a single object with "id"
            if (obj["id"] != null)
                return obj["id"].Value<int>();

            // If the response is an object with a "root" array
            var firstAttachment = obj["root"]?.FirstOrDefault();
            if (firstAttachment != null && firstAttachment["id"] != null)
                return firstAttachment["id"].Value<int>();

            throw new ArgumentNullException("Attachment upload response did not contain an id.");
        }

        public async Task AssociateAttachmentWithTicketAsync(int attachmentId, int ticketId, ILogger log)
        {
            if (string.IsNullOrEmpty(_accessToken))
                await AuthenticateAsync();

            var url = $"{_baseUrl}/api/attachment";

            var payload = new[]
            {
                new
                {
                    id = attachmentId,
                    ticket_id = ticketId
                }
            };

            var json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Failed to associate attachment {attachmentId} with ticket {ticketId}: {responseBody}");
            log.LogInformation("Successfully associated attachment {AttachmentId} with ticket {TicketId}.", attachmentId, ticketId);
        }
    }
}
