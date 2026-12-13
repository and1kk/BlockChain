# ДЗ №11 — P2P-мережа по TCP: синхронізація блоків та автоматична передача транзакцій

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
Підтримує передачу різних типів повідомлень (`"Block"`, `"Transaction"`, `"PING"`, `"PONG"` тощо) одним TCP-протоколом.

### 2. [`Service/P2pService.cs`](../Service/P2pService.cs)
- `TcpListener(IPAddress.Any, port)` — прийом вхідних з'єднань у фоновому потоці (`StartListening()` / `ListenAsync()`).
- `AddPeer(string ip, int port)` — збереження списку пірів без дублікатів і без самопідключення.
- `SendMessageAsync<T>(type, data, ip, port)` — пакування у `NetworkMessage`, серіалізація в UTF-8 JSON і відправка через `TcpClient`.
- `SendBroadcastAsync<T>(type, data)` — розсилка блоків і транзакцій усім підключеним пірам.
- `SendTransactionAsync` та `ProcessMessage(NetworkMessage)` → `HandleTransaction(JsonElement)` — прийом транзакції від іншої ноди, синхронізація лічильника ID (`Transactions.SyncNextId`), потокобезпечна валідація та додавання до мемпулу (`lock (_blockChain) { _blockChain.AddTransactionToMempool(transaction); }`) **до майнінгу блока**.
- `HandleBlock(JsonElement)` — десеріалізація блоку, синхронізація `Transactions.SyncNextId` для всіх транзакцій блоку та потокобезпечне додавання через `lock (_blockChain) { _blockChain.TryAddBlock(block); }`.
- `PING` / `PONG` у `ProcessMessage(NetworkMessage)` — при отриманні `"PING"` нода повертає `"PONG"` у тому самому TCP-з'єднанні (`HandlePing`).
- `PingPeerAsync(ip, port, timeoutMs = 3000)` та `CheckPeersAsync(timeoutMs = 3000)` — надсилають `"PING"` кожній зареєстрованій ноді, вимірюють затримку в мілісекундах (`Stopwatch`) та позначають ноду як `OFFLINE`, якщо відповідь не надійшла протягом 3 секунд або підключення неможливе.

### 3. [`BlockChain.cs`](../BlockChain.cs) та [`Models/Transactions.cs`](../Models/Transactions.cs)
- `MineBlock` та `AddBlock` повертають створений `Block` для миттєвої розсилки пірам.
- `ValidateBlock(Block block, List<Block> chain)` — повна перевірка блоку (непорожність, підписи й баланси, `PrevHash`, `Hash`, складність, `MerkleRoot`).
- `TryAddBlock(Block block)` — перевіряє вхідний блок, додає в `Chain`, видаляє підтверджені транзакції з мемпула та викликає `RevalidateMempool()`.
- `RevalidateMempool()` — повторно перевіряє транзакції, що залишилися в мемпулі, після приходу нового блоку та видаляє невалідні / конфліктні.
- `Transactions.SyncNextId(int observedId)` — запобігає колізії `TxId` між незалежними процесами після прийому блоку або транзакції від іншої ноди.
- Фіксований UTC-час для Genesis-блоку (`2023-06-01T00:00:00Z`), щоб усі вузли починали з однакового Genesis-хешу.

### 4. [`Program.cs`](../Program.cs)
- При старті вузла задаються порт поточного вузла та порт піра (`StartListening()` + `AddPeer`).
- Пункт **1** (`Mine Block`) автоматично викликає `SendBroadcastAsync("Block", newBlock)`.
- Пункт **2** (`Add Transaction`) після успішної валідації та додавання в мемпул автоматично викликає `SendBroadcastAsync("Transaction", tx)`.
- Пункт **19** — налаштування P2P-вузла, додавання пірів та перегляд статусу.
- Пункт **20** — вбудоване демо синхронізації 2 вузлів по TCP (блоки + двостороння передача транзакцій `A → B` та `B → A` до майнінгу).
- Пункт **21** — `Check Peers`: перевірка всіх зареєстрованих пірів через `PING` → `PONG` (статус `ONLINE` / `OFFLINE` і час відповіді в `ms`, таймаут `3000 ms`).

---

## Результати та скріншоти

### 1. Вбудоване P2P-демо (меню 20): 2 вузли по TCP, блоки + передача транзакцій `A → B` і `B → A`
- Node A (порт `15001`) та Node B (порт `15002`) мають однаковий Genesis-хеш (`000571A260C0...`).
- Node A додає `TxId=2` до мемпула → Node B автоматично отримує `TxId=2` у свій мемпул до майнінгу (`Count: 1`).
- Після майнінгу `Block #2` Node B приймає блок і очищає мемпул (`Mempool.Count: 1 → 0`), баланси збігаються (`Alice = 74, Bob = 25, Charlie = 101`), `IsChainValid = True`.
- Зворотний напрямок: Node B додає `TxId=4` до мемпула → Node A автоматично отримує `TxId=4` у свій мемпул до майнінгу (`Count: 1`).

![P2P Demo — 2 вузли по TCP](01_p2p_demo_two_nodes_tcp.png)

### 2. Два окремі процеси `dotnet run` (Console 1: порт `17001` ↔ Console 2: порт `17002`)
Перевірка автоматичної передачі транзакцій в обох напрямках до майнінгу блока на двох незалежних консолях:
- **Node A → Node B:** на Node A додано `TxId=2` (`Alice -> Bob, 15.00, fee 1.00`) → до майнінгу на Node B з'являється `[P2P] Received Transaction TxId=2; added to mempool (Count: 1)` і однаковий `[ID: 2]` у `Mempool` обох консолей.
- **Node B → Node A (зворотний напрямок):** після майнінгу `Block #2` на Node B додано `TxId=4` (`Bob -> Charlie, 20.00, fee 1.00`) → до майнінгу на Node A з'являється `[P2P] Received Transaction TxId=4; added to mempool (Count: 1)` і однаковий `[ID: 4]` у `Mempool` обох консолей.

Повний реальний лог двох консолей: [transaction_propagation_two_nodes.log](transaction_propagation_two_nodes.log).

![P2P — 2 окремі консолі з однаковими TxId](02_p2p_two_separate_processes.png)

### 3. Перевірка доступності пірів (`Check Peers` — меню 21, `PING` / `PONG`)
- Node A (порт `18001`) надсилає `PING` зареєстрованим пірам `127.0.0.1:18002` (активна Node B) та `127.0.0.1:18099` (недоступна).
- `127.0.0.1:18002` повертає `PONG` у тому самому TCP-з'єднанні → `ONLINE | 25 ms`.
- `127.0.0.1:18099` → `OFFLINE | 1 ms (timeout/unreachable)`.
- Після зупинки Node B повторна перевірка `Check Peers` позначає `127.0.0.1:18002` як `OFFLINE`.

![P2P Check Peers — PING/PONG](03_p2p_check_peers_ping_pong.png)
