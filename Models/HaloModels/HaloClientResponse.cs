using Newtonsoft.Json;
using System.Collections.Generic;

namespace SyncroToHalo.Models.HaloModels
{
    public class HaloClientResponse
    {
        [JsonProperty("clients")]
        public List<HaloClient> Clients { get; set; }
    }

    public class HaloClient
    {
        [JsonProperty("id")]
        public int Id { get; set; }
        [JsonProperty("name")]
        public string Name { get; set; }
    }
}
