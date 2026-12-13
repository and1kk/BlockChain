using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using BlockChainP33;
using Models;

namespace Service;

public class P2pService
{
    public event Action? OnStateChanged;
    private readonly BlockChain _blockChain;
    private readonly TcpListener _listener;
    private readonly List<(string Ip, int Port)> _peers;
    private volatile bool _isListening;
    private readonly object _peersLock = new();
    private readonly HashSet<string> _seenBlockHashes = new();
    private readonly HashSet<int> _seenTxIds = new();
    public int Port { get; }
    public bool IsListening => _isListening;
    public IReadOnlyList<(string Ip, int Port)> Peers
    {
        get
        {
            lock (_peersLock)
            {
                return _peers.ToList();
            }
        }
    }

    public P2pService(BlockChain blockChain, int port)
    {
        _blockChain = blockChain;
        Port = port;
        _listener = new TcpListener(IPAddress.Any, port);
        _peers = new List<(string Ip, int Port)>();
    }

    public void AddPeer(string ip, int port)
    {
        if (string.IsNullOrWhiteSpace(ip) || port <= 0)
        {
            return;
        }

        if ((ip == "127.0.0.1" || ip.Equals("localhost", StringComparison.OrdinalIgnoreCase)) && port == Port)
        {
            return;
        }

        bool added = false;
        lock (_peersLock)
        {
            if (!_peers.Any(p => p.Ip.Equals(ip, StringComparison.OrdinalIgnoreCase) && p.Port == port))
            {
                _peers.Add((ip, port));
                added = true;
            }
        }

        if (added)
        {
            OnStateChanged?.Invoke();
        }
    }

    public void StartListening()
    {
        if (_isListening)
        {
            return;
        }

        _listener.Start();
        _isListening = true;
        _ = Task.Run(() => ListenAsync());
    }

    public void StopListening()
    {
        if (!_isListening)
        {
            return;
        }

        _isListening = false;
        _listener.Stop();
    }

    public async Task SendBlockAsync(Block block, string ipAddress, int port)
    {
        await SendMessageAsync("Block", block, ipAddress, port);
    }

    public async Task SendTransactionAsync(Transactions transaction, string ipAddress, int port)
    {
        await SendMessageAsync("Transaction", transaction, ipAddress, port);
    }

    public async Task SendMessageAsync<T>(string type, T data, string ipAddress, int port, int timeoutMs = 3000)
    {
        var message = new NetworkMessage
        {
            Type = type,
            Data = JsonSerializer.SerializeToElement(data)
        };

        var jsonData = JsonSerializer.Serialize(message);
        var bytesToSend = Encoding.UTF8.GetBytes(jsonData);

        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(timeoutMs);
            await client.ConnectAsync(ipAddress, port, cts.Token);
            using var networkStream = client.GetStream();
            await networkStream.WriteAsync(bytesToSend, cts.Token);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[P2P] Failed to send '{type}' to {ipAddress}:{port}: {ex.Message}");
        }
    }

    public async Task SendBroadcastAsync<T>(string type, T data)
    {
        var snapshot = Peers;
        var tasks = snapshot.Select(peer => SendMessageAsync(type, data, peer.Ip, peer.Port));
        await Task.WhenAll(tasks);
    }
     public async Task<NetworkMessage?> SendRequestAsync<T>(string type, T data, string ipAddress, int port, int timeoutMs = 3000)
    {
        var message = new NetworkMessage
        {
            Type = type,
            Data = JsonSerializer.SerializeToElement(data)
        };

        var bytesToSend = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        using var cts = new CancellationTokenSource(timeoutMs);

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(ipAddress, port, cts.Token);
            using var stream = client.GetStream();

            await stream.WriteAsync(bytesToSend, 0, bytesToSend.Length, cts.Token);
            await stream.FlushAsync(cts.Token);
            client.Client.Shutdown(SocketShutdown.Send);

            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
            var responseJson = await reader.ReadToEndAsync(cts.Token);
            if (string.IsNullOrWhiteSpace(responseJson)) return null;

            return JsonSerializer.Deserialize<NetworkMessage>(responseJson);
        }
        catch
        {
            return null;
        }
    }
    public async Task<(bool IsOnline, long LatencyMs)> PingPeerAsync(string ipAddress, int port, int timeoutMs = 3000)
    {
        var pingMessage = new NetworkMessage
        {
            Type = "PING",
            Data = JsonSerializer.SerializeToElement(new { FromPort = Port, TimestampUtc = DateTime.UtcNow })
        };

        var jsonData = JsonSerializer.Serialize(pingMessage);
        var bytesToSend = Encoding.UTF8.GetBytes(jsonData);

        var stopwatch = Stopwatch.StartNew();
        using var cts = new CancellationTokenSource(timeoutMs);

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(ipAddress, port, cts.Token);
            using var networkStream = client.GetStream();

            await networkStream.WriteAsync(bytesToSend, 0, bytesToSend.Length, cts.Token);
            await networkStream.FlushAsync(cts.Token);
            client.Client.Shutdown(SocketShutdown.Send);

            using var reader = new StreamReader(networkStream, Encoding.UTF8, leaveOpen: true);
            var responseJson = await reader.ReadToEndAsync(cts.Token);
            stopwatch.Stop();

            if (!string.IsNullOrWhiteSpace(responseJson))
            {
                var response = JsonSerializer.Deserialize<NetworkMessage>(responseJson);
                if (response != null && string.Equals(response.Type, "PONG", StringComparison.OrdinalIgnoreCase))
                {
                    return (true, stopwatch.ElapsedMilliseconds);
                }
            }

            return (false, stopwatch.ElapsedMilliseconds);
        }
        catch
        {
            stopwatch.Stop();
            return (false, stopwatch.ElapsedMilliseconds);
        }
    }

    public async Task<List<(string Peer, bool IsOnline, long LatencyMs)>> CheckPeersAsync(int timeoutMs = 3000)
    {
        var results = new List<(string Peer, bool IsOnline, long LatencyMs)>();
        List<(string Ip, int Port)> snapshot;
        lock (_peersLock)
        {
            snapshot = _peers.ToList();
        }
        foreach (var peer in snapshot)
        {
            var (isOnline, latencyMs) = await PingPeerAsync(peer.Ip, peer.Port, timeoutMs);
            results.Add(($"{peer.Ip}:{peer.Port}", isOnline, latencyMs));
        }
        return results;
    }

    public async Task ConnectToSeedNodeAsync(string seedIp, int seedPort)
    {
        AddPeer(seedIp, seedPort);

        var peersResp = await SendRequestAsync("GET_PEERS", new { Port }, seedIp, seedPort);
        if (peersResp != null && peersResp.Type == "PEERS")
        {
            var discovered = peersResp.Data.Deserialize<List<PeerDto>>();
            if (discovered != null)
            {
                foreach (var p in discovered)
                {
                    AddPeer(p.Ip, p.Port);
                }
            }
        }

        List<(string Ip, int Port)> peersSnapshot;
        lock (_peersLock)
        {
            peersSnapshot = _peers.ToList();
        }

        var myInfo = new PeerDto { Ip = "127.0.0.1", Port = Port };
        foreach (var peer in peersSnapshot)
        {
            await SendMessageAsync("HELLO", myInfo, peer.Ip, peer.Port);
        }

        bool chainUpdated = false;
        foreach (var peer in peersSnapshot)
        {
            var chainResp = await SendRequestAsync("GET_CHAIN", new { Port }, peer.Ip, peer.Port);
            if (chainResp != null && chainResp.Type == "CHAIN")
            {
                var candidate = chainResp.Data.Deserialize<List<Block>>();
                if (candidate != null)
                {
                    lock (_blockChain)
                    {
                        if (_blockChain.ReplaceChain(candidate))
                        {
                            chainUpdated = true;
                        }
                    }
                }
            }
        }
        if (chainUpdated)
        {
            OnStateChanged?.Invoke();
        }

        bool mempoolUpdated = false;
        foreach (var peer in peersSnapshot)
        {
            var mpResp = await SendRequestAsync("GET_MEMPOOL", new { Port }, peer.Ip, peer.Port);
            if (mpResp != null && mpResp.Type == "MEMPOOL")
            {
                var txs = mpResp.Data.Deserialize<List<Transactions>>();
                if (txs != null)
                {
                    foreach (var tx in txs)
                    {
                        Transactions.SyncNextId(tx.Id);
                        lock (_blockChain)
                        {
                            var (ok, _) = _blockChain.AddTransactionToMempool(tx);
                            if (ok)
                            {
                                _seenTxIds.Add(tx.Id);
                                mempoolUpdated = true;
                            }
                        }
                    }
                }
            }
        }
        if (mempoolUpdated)
        {
            OnStateChanged?.Invoke();
        }
    }

    private async Task ListenAsync()
    {
        while (_isListening)
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync();
                using var networkStream = client.GetStream();
                using var streamReader = new StreamReader(networkStream, Encoding.UTF8, leaveOpen: true);
                var jsonData = await streamReader.ReadToEndAsync();

                if (!string.IsNullOrEmpty(jsonData))
                {
                    var message = JsonSerializer.Deserialize<NetworkMessage>(jsonData);
                    if (message != null)
                    {
                        var response = ProcessMessage(message);
                        if (response != null)
                        {
                            var responseJson = JsonSerializer.Serialize(response);
                            var responseBytes = Encoding.UTF8.GetBytes(responseJson);
                            await networkStream.WriteAsync(responseBytes, 0, responseBytes.Length);
                            await networkStream.FlushAsync();
                        }
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException) when (!_isListening)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[P2P] Error while receiving message: {ex.Message}");
            }
        }
    }

    private NetworkMessage? ProcessMessage(NetworkMessage networkMessage)
    {
        switch (networkMessage.Type)
        {
            case "Block":
                HandleBlock(networkMessage.Data);
                return null;
            case "Transaction":
                HandleTransaction(networkMessage.Data);
                return null;
            case "PING":
                return HandlePing(networkMessage.Data);
            case "PONG":
                Console.WriteLine("[P2P] Received PONG.");
                return null;
            default:
                Console.WriteLine($"[P2P] Unknown message type: {networkMessage.Type}");
                return null;
             case "GET_PEERS":
            return HandleGetPeers();
            case "HELLO":
                HandleHello(networkMessage.Data);
                return null;
            case "GET_CHAIN":
                return HandleGetChain();
            case "GET_MEMPOOL":
                return HandleGetMempool();
            case "GET_MERKLE_PROOF":
                return HandleGetMerkleProof(networkMessage.Data);
        }
    }

    private NetworkMessage HandlePing(JsonElement jsonElement)
    {
        return new NetworkMessage
        {
            Type = "PONG",
            Data = JsonSerializer.SerializeToElement(new { Port, TimestampUtc = DateTime.UtcNow })
        };
    }
private NetworkMessage HandleGetPeers()
    {
        List<PeerDto> list;
        lock (_peersLock)
        {
            list = _peers.Select(p => new PeerDto { Ip = p.Ip, Port = p.Port }).ToList();
        }
        return new NetworkMessage
        {
            Type = "PEERS",
            Data = JsonSerializer.SerializeToElement(list)
        };
    }

    private void HandleHello(JsonElement data)
    {
        var peer = data.Deserialize<PeerDto>();
        if (peer != null && !string.IsNullOrWhiteSpace(peer.Ip) && peer.Port > 0)
        {
            AddPeer(peer.Ip, peer.Port);
        }
    }

    private NetworkMessage HandleGetChain()
    {
        List<Block> chainCopy;
        lock (_blockChain)
        {
            chainCopy = _blockChain.Chain.ToList();
        }
        return new NetworkMessage
        {
            Type = "CHAIN",
            Data = JsonSerializer.SerializeToElement(chainCopy)
        };
    }

    private NetworkMessage HandleGetMempool()
    {
        List<Transactions> mempoolCopy;
        lock (_blockChain)
        {
            mempoolCopy = _blockChain.Mempool.Pending.ToList();
        }
        return new NetworkMessage
        {
            Type = "MEMPOOL",
            Data = JsonSerializer.SerializeToElement(mempoolCopy)
        };
    }

    private NetworkMessage HandleGetMerkleProof(JsonElement data)
    {
        var req = data.Deserialize<MerkleProofRequestDto>();
        var responseDto = new MerkleProofResponseDto { Status = "NotFound" };

        if (req != null)
        {
            lock (_blockChain)
            {
                var (status, tx, block, _) = _blockChain.SearchTransactionById(req.TxId);
                if (status == "Confirmed" && tx != null && block != null)
                {
                    int txIndex = block.Transactions.FindIndex(t => t.Id == tx.Id);
                    var merkleService = new MerkleService();
                    var proof = merkleService.BuildProof(block.Transactions, txIndex);
                    responseDto = new MerkleProofResponseDto
                    {
                        Status = "Found",
                        BlockIndex = block.Index,
                        BlockHash = block.Hash,
                        Transaction = tx,
                        Proof = proof
                    };
                }
                else if (status == "InMempool" && tx != null)
                {
                    responseDto = new MerkleProofResponseDto
                    {
                        Status = "InMempool",
                        Transaction = tx
                    };
                }
            }
        }

        return new NetworkMessage
        {
            Type = "MERKLE_PROOF",
            Data = JsonSerializer.SerializeToElement(responseDto)
        };
    }

    public async Task<MerkleProofResponseDto?> RequestMerkleProofAsync(int txId, string ipAddress, int port, int timeoutMs = 3000)
    {
        var resp = await SendRequestAsync("GET_MERKLE_PROOF", new MerkleProofRequestDto { TxId = txId }, ipAddress, port, timeoutMs);
        if (resp != null && resp.Type == "MERKLE_PROOF")
        {
            return resp.Data.Deserialize<MerkleProofResponseDto>();
        }
        return null;
    }
    private void HandleTransaction(JsonElement jsonElement)
    {
        var transaction = jsonElement.Deserialize<Transactions>();
        if (transaction == null)
        {
            return;
        }

        if (!_seenTxIds.Add(transaction.Id))
        {
            return;
        }

        Transactions.SyncNextId(transaction.Id);

        (bool isValid, string errorMessage) result;
        lock (_blockChain)
        {
            result = _blockChain.AddTransactionToMempool(transaction);
        }

        if (result.isValid)
        {
            Console.WriteLine($"\n[P2P] Received Transaction TxId={transaction.Id}; added to mempool (Count: {_blockChain.Mempool.Count}).");
            OnStateChanged?.Invoke();
            _ = SendBroadcastAsync("Transaction", transaction);
        }
        else if (result.errorMessage.Contains("already", StringComparison.OrdinalIgnoreCase) ||
                 result.errorMessage.Contains("вже", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"\n[P2P] Received duplicate Transaction TxId={transaction.Id}; mempool already contains it.");
        }
        else
        {
            Console.WriteLine($"\n[P2P] Rejected Transaction TxId={transaction.Id}: {result.errorMessage}");
        }
    }

    private void HandleBlock(JsonElement jsonElement)
    {
        var block = jsonElement.Deserialize<Block>();
        if (block == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(block.Hash) || !_seenBlockHashes.Add(block.Hash))
        {
            return;
        }

        if (block.Transactions != null)
        {
            foreach (var tx in block.Transactions)
            {
                Transactions.SyncNextId(tx.Id);
            }
        }

        bool added;
        lock (_blockChain)
        {
            added = _blockChain.TryAddBlock(block);
        }

        if (added)
        {
            Console.WriteLine($"\n[P2P] Received and added Block #{block.Index} (Hash: {block.Hash[..Math.Min(12, block.Hash.Length)]}...)");
            OnStateChanged?.Invoke();
            _ = SendBroadcastAsync("Block", block);
        }
        else
        {
            Console.WriteLine($"\n[P2P] Rejected incoming Block #{block.Index} (validation failed).");
        }
    }
}
