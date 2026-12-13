# ДЗ №11 — P2P-мережа (TCP, `NetworkMessage`, `P2pService`, `TryAddBlock`, `RevalidateMempool`)

## Що реалізовано

### 1. [`Models/NetworkMessage.cs`](../Models/NetworkMessage.cs)
Універсальний JSON-конверт для мережевих повідомлень між вузлами:
```csharp
public class NetworkMessage
{
    public string Type { get; set; } = string.Empty;
    public JsonElement Data { get; set; }
}
```
Дозволяє передавати різні типи повідомлень (`"Block"`, у майбутньому `"Transaction"`, `"Peers"` тощо) одним TCP-протоколом.

### 2. [`Service/P2pService.cs`](../Service/P2pService.cs)
- `TcpListener(IPAddress.Any, port)` — прийом вхідних з'єднань у фоновому потоці (`StartListening()` / `ListenAsync()`).
- `AddPeer(string ip, int port)` — збереження списку пірів без дублікатів і без самопідключення.
- `SendMessageAsync<T>(type, data, ip, port)` — пакування у `NetworkMessage`, серіалізація в UTF-8 JSON і відправка через `TcpClient`.
- `SendBroadcastAsync<T>(type, data)` — розсилка повідомлення всім підключеним пірам.
- `ProcessMessage(NetworkMessage)` → `HandleBlock(JsonElement)` — десеріалізація блоку та потокобезпечне додавання через `lock (_blockChain) { _blockChain.TryAddBlock(block); }`.

### 3. [`BlockChain.cs`](../BlockChain.cs)
- `MineBlock` та `AddBlock` повертають створений `Block` для миттєвої розсилки пірам.
- `ValidateBlock(Block block, List<Block> chain)` — повна перевірка блоку:
  1. блок не порожній і містить транзакції;
  2. валідність транзакцій, підписів і балансів (`ValidateBlockTransactions`);
  3. збіг `PrevHash` із `Hash` останнього блоку ланцюжка;
  4. коректність `Hash` (`ComputeBlockHash`);
  5. відповідність складності (`DifficultyAtMining` нулів на початку хешу);
  6. коректність `MerkleRoot` (`ComputeMerkleRoot`).
- `IsChainValid()` використовує `ValidateBlock(Chain[i], Chain.Take(i).ToList())`.
- `TryAddBlock(Block block)` — перевіряє вхідний блок від іншого вузла, додає в `Chain`, видаляє підтверджені транзакції з мемпула та викликає `RevalidateMempool()`.
- `RevalidateMempool()` — повторно перевіряє транзакції, що залишилися в мемпулі, після приходу нового блоку та видаляє невалідні / конфліктні.
- Фіксований UTC-час для Genesis-блоку (`2023-06-01T00:00:00Z`), щоб усі вузли в P2P-мережі починали з однакового Genesis-хешу.

### 4. [`Program.cs`](../Program.cs) та сумісність серіалізації
- При старті вузла задаються порт поточного вузла та порт піра (`StartListening()` + `AddPeer`).
- Пункт **1** (`Mine Block`) автоматично викликає `SendBroadcastAsync("Block", newBlock)`.
- Пункт **19** — налаштування P2P-вузла, додавання пірів та перегляд статусу.
- Пункт **20** — вбудоване демо синхронізації 2 вузлів по TCP.
- У [`Block.cs`](../Block.cs), [`Models/Transactions.cs`](../Models/Transactions.cs) та [`MiningService.cs`](../MiningService.cs) забезпечено точну JSON-серіалізацію та єдиний формат `TimeStamp.ToString("o")` для майнінгу і перевірки хешу.

---

## Результати та скріншоти

### 1. Вбудоване P2P-демо (меню 20): 2 вузли по TCP, майнінг, розсилка, валідація та `RevalidateMempool`
- Node A (порт `15001`) та Node B (порт `15002`) мають однаковий Genesis-хеш (`000571A260C0...`).
- Node A майнить `Block #1` і `Block #2` та розсилає через `SendBroadcastAsync("Block", ...)`.
- Node B приймає обидва блоки по TCP, проходить `ValidateBlock`, очищає підтверджену транзакцію з мемпула (`Mempool.Count: 1 → 0`), баланси збігаються (`Alice = 74, Bob = 25, Charlie = 101`), `IsChainValid = True`.

![P2P Demo — 2 вузли по TCP](01_p2p_demo_two_nodes_tcp.png)

### 2. Синхронізація між двома окремими процесами `dotnet run` (порти `16001` ↔ `16002`)
- Node 1 (порт `16001`, пір `127.0.0.1:16002`) майнить `Block #1` (`Hash: 00006B9C9FA2...`) і розсилає його піру.
- Окремий процес Node 2 (порт `16002`) автоматично отримує `[P2P] Received and added Block #1 (Hash: 00006B9C9FA2...)` і відображає синхронізований ланцюжок у `Display Blockchain`.

![P2P — 2 окремих процеси](02_p2p_two_separate_processes.png)
