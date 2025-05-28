using Newtonsoft.Json;

namespace SyncroToHalo.Models.HaloModels
{
    public class HaloCreateTicketResponse
    {
        [JsonProperty("id")]
        public int Id { get; set; }
    }
}
