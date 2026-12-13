using System.Text.Json;
using BlockChainP33;
using Models;
using WalletApp;

namespace Service;

public class NodeStorageService
{
    private readonly string _dataDir;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };
    private readonly object _fileLock = new();

    public NodeStorageService(string dataDir)
    {
        _dataDir = dataDir;
        Directory.CreateDirectory(_dataDir);
    }

    private void SaveJsonAtomic<T>(string fileName, T data)
    {
        lock (_fileLock)
        {
            var path = Path.Combine(_dataDir, fileName);
            var tmpPath = path + ".tmp";
            var json = JsonSerializer.Serialize(data, _jsonOptions);
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, path, overwrite: true);
        }
    }

    private bool TryLoadJson<T>(string fileName, out T? result)
    {
        result = default;
        var path = Path.Combine(_dataDir, fileName);
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            var json = File.ReadAllText(path);
            result = JsonSerializer.Deserialize<T>(json, _jsonOptions);
            return result != null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Storage] Пошкоджений або невалідний файл {fileName}: {ex.Message}");
            return false;
        }
    }

    public void SaveChain(List<Block> chain)
    {
        SaveJsonAtomic("chain.json", chain);
    }

    public List<Block>? LoadChain()
    {
        if (TryLoadJson<List<Block>>("chain.json", out var chain))
        {
            return chain;
        }
        else
        {
            return null;
        }
    }

    public void SaveMempool(IReadOnlyList<Transactions> txs)
    {
        SaveJsonAtomic("mempool.json", txs);
    }

    public List<Transactions>? LoadMempool()
    {
        if (TryLoadJson<List<Transactions>>("mempool.json", out var mempool))
        {
            return mempool;
        }
        else
        {
            return null;
        }
    }

    public void SaveWallets(List<Wallet> wallets, string? activeAddress)
    {
        var dto = new WalletStateDto
        {
            ActiveWalletAddress = activeAddress,
            Wallets = wallets.Select(w => new WalletDto
            {
                Address = w.Address,
                Name = w.Name,
                PrivateKey = w.PrivateKey,
                PublicKey = w.PublicKey
            }).ToList()
        };
        SaveJsonAtomic("wallets.json", dto);
    }

    public WalletStateDto? LoadWallets()
    {
        if (TryLoadJson<WalletStateDto>("wallets.json", out var wallets))
        {
            return wallets;
        }
        else
        {
            return null;
        }
    }

    public void SavePeers(IReadOnlyList<(string Ip, int Port)> peers)
    {
        var list = peers.Select(p => new PeerDto { Ip = p.Ip, Port = p.Port }).ToList();
        SaveJsonAtomic("peers.json", list);
    }

    public List<PeerDto>? LoadPeers()
    {
        if (TryLoadJson<List<PeerDto>>("peers.json", out var peers))
        {
            return peers;
        }
        else
        {
            return null;
        }
    }
}
