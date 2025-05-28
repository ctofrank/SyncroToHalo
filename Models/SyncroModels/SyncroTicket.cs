using System.Collections.Generic;

namespace SyncroToHalo.Models.SyncroModels
{
    public class SyncroTicket
    {
        public SyncroCustomer customer { get; set; }
        public string subject { get; set; }
        public List<SyncroComment> comments { get; set; }
        public List<SyncroAttachment> attachments { get; set; }
        public int number { get; set; }
        public int id { get; set; }
    }
}
