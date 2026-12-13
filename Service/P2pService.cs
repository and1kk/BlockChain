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
    private readonly BlockChain _blockChain;
    private readonly TcpListener _listener;
    private readonly List<(string Ip, int Port)> _peers;
    private volatile bool _isListening;

    public int Port { get; }
    public bool IsListening => _isListening;
    public IReadOnlyList<(string Ip, int Port)> Peers => _peers.AsReadOnly();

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

        if (!_peers.Any(p => p.Ip.Equals(ip, StringComparison.OrdinalIgnoreCase) && p.Port == port))
        {
            _peers.Add((ip, port));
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

    public async Task SendMessageAsync<T>(string type, T data, string ipAddress, int port)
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
            await client.ConnectAsync(ipAddress, port);
            using var networkStream = client.GetStream();
            await networkStream.WriteAsync(bytesToSend, 0, bytesToSend.Length);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[P2P] Failed to send '{type}' to {ipAddress}:{port}: {ex.Message}");
        }
    }

    public async Task SendBroadcastAsync<T>(string type, T data)
    {
        foreach (var peer in _peers)
        {
            await SendMessageAsync(type, data, peer.Ip, peer.Port);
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
        foreach (var peer in _peers)
        {
            var (isOnline, latencyMs) = await PingPeerAsync(peer.Ip, peer.Port, timeoutMs);
            results.Add(($"{peer.Ip}:{peer.Port}", isOnline, latencyMs));
        }
        return results;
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

    private void HandleTransaction(JsonElement jsonElement)
    {
        var transaction = jsonElement.Deserialize<Transactions>();
        if (transaction == null)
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
        }
        else
        {
            Console.WriteLine($"\n[P2P] Rejected incoming Block #{block.Index} (validation failed).");
        }
    }
}
