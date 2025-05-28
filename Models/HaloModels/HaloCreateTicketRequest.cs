using System.Collections.Generic;

namespace SyncroToHalo.Models.HaloModels
{
    public class HaloCreateTicketRequest
    {
        public string Summary { get; set; }
        public string Details { get; set; }
        public int ClientId { get; set; }
        public List<FileAttachment> FileAttachments { get; set; }

    }
}
