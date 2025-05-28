using System.Collections.Generic;

namespace SyncroToHalo.Models.SyncroModels
{
    public class SyncroTicketWithAttachments
    {
        public SyncroTicket Ticket { get; set; }
        public List<FileAttachment> FileAttachments { get; set; }
    }
}
