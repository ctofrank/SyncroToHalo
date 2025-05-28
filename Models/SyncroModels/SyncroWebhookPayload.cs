namespace SyncroToHalo.Models.SyncroModels
{
    internal class SyncroWebhookPayload
    {
        public SyncroAttributes attributes { get; set; }
    }
    internal class SyncroAttributes
    {
        public int id { get; set; }
        public int number { get; set; }
    }
}
