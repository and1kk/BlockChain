using System.Text.Json.Serialization;

namespace BlockChainP33;

public class Block
{
    public int Index { get; set; }
    public List<Models.Transactions> Transactions { get; set; } = new List<Models.Transactions>();
    public string PrevHash { get; set; } = string.Empty;
    [JsonIgnore]
    public string PreviousHash
    {
        get => PrevHash;
        set => PrevHash = value;
    }
    public DateTime TimeStamp { get; set; }
    [JsonIgnore]
    public DateTime Timestamp
    {
        get => TimeStamp;
        set => TimeStamp = value;
    }
    public string Hash { get; set; } = string.Empty;

    public string MerkleRoot { get; set; } = string.Empty;
    public int Nonce { get; set; } = 0;
    public long TimeStampUnix => new DateTimeOffset(TimeStamp).ToUnixTimeSeconds();
    public decimal MiningDuration { get; set; }
    public int DifficultyAtMining { get; set; }
    public string MarkleRoot { get; set; } = string.Empty;
    public int Attempts { get; set; }

}
