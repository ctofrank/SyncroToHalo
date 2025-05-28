using Microsoft.Extensions.Logging;
using SyncroToHalo.Models.HaloModels;
using SyncroToHalo.Models.SyncroModels;
using System;
using System.Net;
using System.Linq;

namespace SyncroToHalo.Helpers
{
    public static class HaloTicketFormatter
    {
        public static HaloCreateTicketRequest FormatTicketToHtml(SyncroTicket syncroTicket, string syncroBaseUrl, ILogger log)
        {
            if (syncroTicket == null)
            {
                log.LogError("Invalid ticket data provided for formatting to HTML.");
                throw new ArgumentNullException(nameof(syncroTicket), "Ticket data cannot be null.");
            }
            
            // Format contact info
            string contactInfo = syncroTicket.comments[0].body;
            string formattedContactInfo = contactInfo
                .Replace("\\n", "\n")
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Trim();

            if (formattedContactInfo.StartsWith("Contact Info:", StringComparison.OrdinalIgnoreCase))
            {
                formattedContactInfo = formattedContactInfo.Substring("Contact Info:".Length).TrimStart();
            }
            formattedContactInfo = WebUtility.HtmlEncode(formattedContactInfo).Replace("\n", "<br>");


            // Format description
            string descriptionComment = syncroTicket.comments[1].body ?? "";
            string description = "";

            var descMatch = System.Text.RegularExpressions.Regex.Match(descriptionComment, @"Description:\s*(.*)", System.Text.RegularExpressions.RegexOptions.Singleline);
            if (descMatch.Success)
                description = descMatch.Groups[1].Value.Trim();
            string formattedDescription = WebUtility.HtmlEncode(description).Replace("\n", "<br>");

            // Format screenshot line
            string screenshotsLine = "";
            if (syncroTicket.attachments.Any())
            {
                var fileNames = string.Join(", ", syncroTicket.attachments.Select(a => WebUtility.HtmlEncode(a.file_name)));
                screenshotsLine = $"<br><br><b>Screenshots attached:</b> {fileNames}";
            }

            var haloTicket = new HaloCreateTicketRequest();
            haloTicket.Summary = syncroTicket.subject;
            haloTicket.Details = $"<b>Company Name:</b><br>{syncroTicket.customer.business_name}<br><br><b>Contact Info:</b><br>{formattedContactInfo}<br><br><b>Description:</b><br>{formattedDescription}{screenshotsLine}";
            haloTicket.Details += $"<br><br><b>Syncro Information:</b><br>Ticket Number: {syncroTicket.number}<br>Ticket URL: <a href=\"{syncroBaseUrl}/tickets/{syncroTicket.id}\">{syncroBaseUrl}/tickets/{syncroTicket.id}</a>";


            return haloTicket;
        }
    }
}
