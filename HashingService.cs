using System.Security.Cryptography;
using System.Text;

namespace BlockChainP33;

public class HashingService
{
    public string ComputeHash(string input)
    {
        using var sha256 = SHA256.Create();
        byte[] bytes = Encoding.UTF8.GetBytes(input);
        byte[] hashBytes = sha256.ComputeHash(bytes);
        return Convert.ToHexString(hashBytes);
    }

    public string ComputeBlockHash(Block block)
    {
        string rawData = $"{block.Index}{block.TimeStamp.ToString("o")}{block.PrevHash}{block.MerkleRoot}{block.DifficultyAtMining}{block.Nonce}";
        return ComputeHash(rawData);
    }
}
