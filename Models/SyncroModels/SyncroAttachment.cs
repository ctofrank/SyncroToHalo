namespace SyncroToHalo.Models.SyncroModels
{
    /// <summary>
    /// Contains metadata information about an attachment in Syncro.
    /// Actual file content is included in the SyncroTicketWithAttachments 
    /// model.
    /// </summary>
    public class SyncroAttachment
    {
        public int id { get; set; }
        public string file_name { get; set; }
        public SyncroAttachmentFile file { get; set; }
    }
}
