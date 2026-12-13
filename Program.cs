using BlockChainP33;
using Models;
using Service;
using WalletApp;

var displayService = new DisplayService();
var transactionService = new TransactionService();
var walletService = new WalletService();
var balanceService = new BalanceService();
var bobWallet = walletService.CreateWallet("Bob");
var aliceWallet = walletService.CreateWallet("Alice");
var charlieWallet = walletService.CreateWallet("Charlie");
var ticketOfficeWallet = walletService.CreateWallet("TicketOffice");
var blockChainService = new BlockChain(4);
var ticketOrderService = new TicketOrderService();

P2pService? p2pService = null;
int myPort = 0;
Console.Write("Введіть порт свого вузла (Enter — пропустити P2P): ");
var portInput = Console.ReadLine()?.Trim();
if (int.TryParse(portInput, out int parsedPort) && parsedPort > 0)
{
    myPort = parsedPort;
}

var wallets = new Dictionary<string, Wallet>(StringComparer.OrdinalIgnoreCase)
{
    ["Bob"] = bobWallet,
    ["Alice"] = aliceWallet,
    ["Charlie"] = charlieWallet,
    ["TicketOffice"] = ticketOfficeWallet
};

Wallet activeWallet = bobWallet;

string nodeFolder = myPort > 0 ? $"node_{myPort}" : "node_default";
var storage = new NodeStorageService(Path.Combine("data", nodeFolder));

var loadedChain = storage.LoadChain();
if (loadedChain != null)
{
    if (blockChainService.TryLoadChain(loadedChain))
    {
        Console.WriteLine($"[Storage] Відновлено блокчейн ({blockChainService.Chain.Count} блоків).");
    }
    else
    {
        Console.WriteLine("[Storage] Збережений блокчейн невалідний! Використовується чистий стан.");
    }
}

var loadedMempool = storage.LoadMempool();
if (loadedMempool != null)
{
    int restored = 0;
    foreach (var tx in loadedMempool)
    {
        Transactions.SyncNextId(tx.Id);
        var (ok, _) = blockChainService.AddTransactionToMempool(tx);
        if (ok)
        {
            restored++;
        }
    }
    Console.WriteLine($"[Storage] Відновлено транзакцій у Mempool: {restored}/{loadedMempool.Count}.");
}

var loadedWallets = storage.LoadWallets();
if (loadedWallets != null && loadedWallets.Wallets.Count > 0)
{
    wallets.Clear();
    foreach (var w in loadedWallets.Wallets)
    {
        wallets[w.Name] = new Wallet(w.Address, w.Name, w.PrivateKey, w.PublicKey);
    }

    var foundActive = wallets.Values.FirstOrDefault(w =>
        string.Equals(w.Address, loadedWallets.ActiveWalletAddress, StringComparison.OrdinalIgnoreCase));
    activeWallet = foundActive ?? wallets.Values.First();
    Console.WriteLine($"[Storage] Відновлено гаманців: {wallets.Count}. Активний: {activeWallet.Name}");
}

void SaveAllState()
{
    lock (blockChainService)
    {
        storage.SaveChain(blockChainService.Chain);
        storage.SaveMempool(blockChainService.Mempool.Pending);
    }
    storage.SaveWallets(wallets.Values.ToList(), activeWallet.Address);
    if (p2pService != null)
    {
        storage.SavePeers(p2pService.Peers);
    }
}

if (myPort > 0)
{
    p2pService = new P2pService(blockChainService, myPort);
    p2pService.StartListening();
    Console.WriteLine($"[P2P] Вузол слухає порт {myPort}.");

    var loadedPeers = storage.LoadPeers();
    if (loadedPeers != null)
    {
        foreach (var peer in loadedPeers)
        {
            p2pService.AddPeer(peer.Ip, peer.Port);
        }
        Console.WriteLine($"[Storage] Відновлено пірів: {p2pService.Peers.Count}.");
    }

    p2pService.OnStateChanged += SaveAllState;

    Console.Write("Введіть IP seed-вузла (Enter = 127.0.0.1, 'n' — пропустити): ");
    var seedIp = Console.ReadLine()?.Trim() ?? "";
    if (!seedIp.Equals("n", StringComparison.OrdinalIgnoreCase))
    {
        if (string.IsNullOrWhiteSpace(seedIp)) seedIp = "127.0.0.1";
        Console.Write("Введіть порт seed-вузла (Enter — пропустити): ");
        var otherPortInput = Console.ReadLine()?.Trim();
        if (int.TryParse(otherPortInput, out int otherPort) && otherPort > 0)
        {
            await p2pService.ConnectToSeedNodeAsync(seedIp, otherPort);
            Console.WriteLine($"[P2P] Підключено до seed-ноди {seedIp}:{otherPort}. Пірів: {p2pService.Peers.Count}");
        }
    }
}

SaveAllState();

Wallet GetOrCreateWallet(string name)
{
    if (!wallets.TryGetValue(name, out var wallet))
    {
        wallet = walletService.CreateWallet(name);
        wallets[name] = wallet;
        SaveAllState();
    }
    return wallet;
}

while (true)
{
    string p2pStatus = p2pService != null && p2pService.IsListening
        ? $"Port: {p2pService.Port}, Peers: {p2pService.Peers.Count}"
        : "OFF";
    Console.WriteLine($"\n=== Blockchain Menu (Mempool: {blockChainService.Mempool.Count} | Expired Removed: {blockChainService.Mempool.RemovedExpiredCount} | P2P: {p2pStatus}) ===");
    Console.WriteLine("1. Mine Block (mine pending transactions from mempool)");
    Console.WriteLine("2. Add Transaction (custom sender, recipient, amount & fee)");
    Console.WriteLine("3. Display Blockchain");
    Console.WriteLine("4. Display Mempool (pending transactions & waiting time)");
    Console.WriteLine("5. Validate Blockchain");
    Console.WriteLine("6. Display Wallet Balances");
    Console.WriteLine("7. Add 7 Sample Transactions to Mempool");
    Console.WriteLine("8. Fair Selection Demo (20 from Alice + 1 from Bob & Charlie)");
    Console.WriteLine("9. Mining Statistics (coins created via Coinbase)");
    Console.WriteLine("10. Fee Priority Mining Demo");
    Console.WriteLine("11. Security Test: Spoofed Sender (Bob signs as Alice)");
    Console.WriteLine("12. Fee Validation Test (Fee > Amount & Fee < 0)");
    Console.WriteLine("13. Economy Audit (balances, fees & mined supply)");
    Console.WriteLine("14. Balance & Fee Scenarios Demo (50 coins initial balance)");
    Console.WriteLine("15. Перевірити замовлення (каса квитків на концерт)");
    Console.WriteLine("16. Демо: Каса квитків на концерт (2 замовлення + Economy Audit)");
    Console.WriteLine("17. Merkle demo: maxTransactionsPerBlock = 4, 2, 1 (дерево та довжина доказу)");
    Console.WriteLine("18. VerifyTransactionInChain(txId)");
    Console.WriteLine("19. [P2P] Налаштувати вузол / додати піра (AddPeer) та статус");
    Console.WriteLine("20. [P2P] Демо: 2 вузли по TCP (майнінг, розсилка, валідація, RevalidateMempool)");
    Console.WriteLine("21. [P2P] Check Peers (PING/PONG статус та затримка в ms)");
    Console.WriteLine("22. Wallets (create / select active)");
    Console.WriteLine("23. Explorer & Merkle Proof (local search / remote P2P proof)");
    Console.WriteLine("0. Exit");
    Console.Write("Select an option: ");

    var input = Console.ReadLine()?.Trim();
    Console.WriteLine();

    switch (input)
    {
        case "1":
        {
            Console.WriteLine($"Mining to active wallet: {activeWallet.Name}");
            var newBlock = blockChainService.MineBlock(activeWallet.Address);
            SaveAllState();
            if (p2pService != null && p2pService.Peers.Count > 0)
            {
                await p2pService.SendBroadcastAsync("Block", newBlock);
                Console.WriteLine($"Block #{newBlock.Index} sent to {p2pService.Peers.Count} peer(s).");
            }
            break;
        }
        case "2":
        {
            Console.WriteLine($"From: {activeWallet.Name} ({activeWallet.Address})");
            Console.Write("To (address or wallet name): ");
            string recipientInput = Console.ReadLine()?.Trim() ?? "";
            string toAddress = wallets.TryGetValue(recipientInput, out var knownWallet)
                ? knownWallet.Address
                : recipientInput;

            if (!WalletService.IsValidAddress(toAddress))
            {
                Console.WriteLine("Invalid recipient address.");
                break;
            }

            Console.Write("Amount: ");
            if (!decimal.TryParse(Console.ReadLine()?.Trim(), out decimal amount) || amount <= 0)
            {
                Console.WriteLine("Invalid amount.");
                break;
            }

            Console.Write("Fee (Enter = 1): ");
            string feeRaw = Console.ReadLine()?.Trim() ?? "";
            decimal fee = string.IsNullOrWhiteSpace(feeRaw) ? 1m : (decimal.TryParse(feeRaw, out decimal parsedFee) ? parsedFee : -1m);
            if (fee < 0)
            {
                Console.WriteLine("Invalid fee.");
                break;
            }

            try
            {
                var tx = transactionService.CreateTransaction(activeWallet.Address, toAddress, amount, fee, activeWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                if (ok)
                {
                    SaveAllState();
                    Console.WriteLine($"Tx #{tx.Id} added to mempool.");
                    if (p2pService != null && p2pService.Peers.Count > 0)
                    {
                        await p2pService.SendBroadcastAsync("Transaction", tx);
                    }
                }
                else
                {
                    Console.WriteLine($"Rejected: {err}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
            break;
        }
        case "3":
            displayService.DisplayChain(blockChainService);
            break;
        case "4":
            displayService.DisplayMempool(blockChainService.Mempool);
            break;
        case "5":
        {
            var isValid = blockChainService.IsChainValid();
            Console.WriteLine($"Is Chain valid? {isValid}");
            break;
        }
        case "6":
        {
            blockChainService.Mempool.RemoveExpiredTransactions();
            var allConfirmed = blockChainService.Chain.SelectMany(b => b.Transactions).ToList();
            var pending = blockChainService.Mempool.Pending;
            foreach (var w in wallets.Values)
            {
                var (confirmed, reserved, available) = balanceService.GetWalletBalances(w.Address, allConfirmed, pending);
                string mark = string.Equals(w.Address, activeWallet.Address, StringComparison.OrdinalIgnoreCase) ? " *" : "";
                Console.WriteLine($"{w.Name}{mark} ({w.Address}) -> Confirmed: {confirmed:F2}, Reserved: {reserved:F2}, Available: {available:F2}");
            }
            break;
        }
        case "7":
        {
            Console.WriteLine("=== Додаємо 7 транзакцій від Alice у мемпул (по 10 монет з різними комісіями Fee) ===");
            Wallet[] recipients = { bobWallet, charlieWallet };
            decimal[] sampleFees = { 1m, 5m, 2m, 10m, 3m, 8m, 4m };
            for (int i = 1; i <= 7; i++)
            {
                var toWallet = recipients[(i - 1) % recipients.Length];
                decimal fee = sampleFees[i - 1];
                var tx = transactionService.CreateTransaction(aliceWallet.Address, toWallet.Address, 10m, fee, aliceWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                if (ok)
                {
                    SaveAllState();
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"  [{i}/7] OK: #{tx.Id} Alice -> {toWallet.Name} (сума: 10, комісія: {fee})");
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"  [{i}/7] Відхилено: {err}");
                    Console.ResetColor();
                }
            }
            Console.WriteLine($"У мемпулі зараз: {blockChainService.Mempool.Count} транзакцій.");
            break;
        }
        case "8":
        {
            // Поповнюємо баланси, якщо комусь не вистачає монет для тесту
            var originalOut = Console.Out;
            using (var muted = new StringWriter())
            {
                Console.SetOut(muted);
                if (blockChainService.GetBalance(aliceWallet.Address) < 60m)
                    blockChainService.AddBlock(new List<Transactions>(), aliceWallet.Address);
                if (blockChainService.GetBalance(bobWallet.Address) < 6m)
                    blockChainService.AddBlock(new List<Transactions>(), bobWallet.Address);
                if (blockChainService.GetBalance(charlieWallet.Address) < 6m)
                    blockChainService.AddBlock(new List<Transactions>(), charlieWallet.Address);
                Console.SetOut(originalOut);
            }

            // Alice: 20 транзакцій по 2 монети + 1 fee (60), Bob: 1 (5 + 1 fee), Charlie: 1 (5 + 1 fee)
            int added = 0;
            for (int i = 1; i <= 20; i++)
            {
                var tx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 2m, 1m, aliceWallet);
                if (blockChainService.AddTransactionToMempool(tx).isValid) added++;
            }

            var bobTx = transactionService.CreateTransaction(bobWallet.Address, charlieWallet.Address, 5m, 1m, bobWallet);
            if (blockChainService.AddTransactionToMempool(bobTx).isValid) added++;

            var charlieTx = transactionService.CreateTransaction(charlieWallet.Address, aliceWallet.Address, 5m, 1m, charlieWallet);
            if (blockChainService.AddTransactionToMempool(charlieTx).isValid) added++;

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Додано {added} транзакцій у мемпул (Alice: 20, Bob: 1, Charlie: 1). У мемпулі зараз: {blockChainService.Mempool.Count}");
            Console.ResetColor();
            break;
        }
        case "9":
            displayService.DisplayMiningStatistics(blockChainService);
            break;
        case "10":
        {
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("=== АВТО-ДЕМО: КОМІСІЇ (FEE) ТА ПРІОРИТЕТНИЙ МАЙНІНГ ===");
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[1/6] Майнимо початковий блок для Alice (+100 монет)...");
            Console.ResetColor();
            blockChainService.MineBlock(aliceWallet.Address);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[2/6] Додаємо транзакції від Alice з різними комісіями Fee (1, 5, 2, 10, 3, 8, 4)...");
            Console.ResetColor();
            Wallet[] demoRecipients = { bobWallet, charlieWallet };
            decimal[] demoFees = { 1m, 5m, 2m, 10m, 3m, 8m, 4m };
            for (int i = 0; i < demoFees.Length; i++)
            {
                var toWallet = demoRecipients[i % demoRecipients.Length];
                var tx = transactionService.CreateTransaction(aliceWallet.Address, toWallet.Address, 10m, demoFees[i], aliceWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                if (ok)
                {
                    SaveAllState();
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"  [{i + 1}/7] OK: #{tx.Id} Alice -> {toWallet.Name} (сума: 10, комісія: {demoFees[i]})");
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"  [{i + 1}/7] Відхилено: {err}");
                    Console.ResetColor();
                }
            }

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[3/6] Стан Mempool ДО майнінгу:");
            Console.ResetColor();
            displayService.DisplayMempool(blockChainService.Mempool);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[4/6] Майнимо блок (макс. 5 транзакцій, обираються з найбільшою комісією Fee)...");
            Console.ResetColor();
            blockChainService.MineBlock(aliceWallet.Address);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[5/6] Весь ланцюжок (у новому блоці Coinbase = винагорода + сума комісій):");
            Console.ResetColor();
            displayService.DisplayChain(blockChainService);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("[6/6] Залишок у Mempool, баланси та валідність:");
            Console.ResetColor();
            displayService.DisplayMempool(blockChainService.Mempool);
            Console.WriteLine($"\nБаланси: Alice = {blockChainService.GetBalance(aliceWallet.Address):F2} | Bob = {blockChainService.GetBalance(bobWallet.Address):F2} | Charlie = {blockChainService.GetBalance(charlieWallet.Address):F2}");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Is Chain valid? {blockChainService.IsChainValid()}");
            Console.ResetColor();
            break;
        }
        case "11":
        {
            if (blockChainService.GetBalance(aliceWallet.Address) < 11m)
            {
                blockChainService.MineBlock(aliceWallet.Address);
            }

            try
            {
                var tx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10m, 1m, bobWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                if (!ok)
                {
                    Console.WriteLine(err);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            break;
        }
        case "12":
        {
            if (blockChainService.GetBalance(aliceWallet.Address) < 30m)
            {
                blockChainService.MineBlock(aliceWallet.Address);
            }

            try
            {
                var tx1 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10m, 15m, aliceWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx1);
                if (!ok) Console.WriteLine(err);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }

            try
            {
                var tx2 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10m, -5m, aliceWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx2);
                if (!ok) Console.WriteLine(err);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            break;
        }
        case "13":
            displayService.DisplayEconomyAudit(blockChainService, wallets.Values);
            break;
        case "14":
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("======================================================================");
            Console.WriteLine("     BALANCE & FEE SCENARIOS DEMO (INITIAL BALANCE = 50, MINER = CHARLIE)");
            Console.WriteLine("======================================================================");
            Console.ResetColor();

            // --- SCENARIO 1 ---
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Scenario 1] Multiple transactions totaling exact balance (50) -> Alice balance = 0");
            Console.ResetColor();
            var chain1 = new BlockChain(3, miningReward: 50m);
            chain1.MineBlock(aliceWallet.Address);
            Console.WriteLine($"Initial balance -> Alice: {chain1.GetBalance(aliceWallet.Address):F2}");

            var s1Tx1 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 20m, 5m, aliceWallet);
            var (s1Ok1, s1Err1) = chain1.AddTransactionToMempool(s1Tx1);
            Console.WriteLine($"  Tx1 (20 + 5 fee = 25): {(s1Ok1 ? "Accepted" : $"Rejected ({s1Err1})")}");

            var s1Tx2 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 20m, 5m, aliceWallet);
            var (s1Ok2, s1Err2) = chain1.AddTransactionToMempool(s1Tx2);
            Console.WriteLine($"  Tx2 (20 + 5 fee = 25): {(s1Ok2 ? "Accepted" : $"Rejected ({s1Err2})")}");

            chain1.MineBlock(charlieWallet.Address);
            int s1Confirmed = chain1.Chain[^1].Transactions.Count(t => !t.isCoinbase);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"  Confirmed in block #{chain1.Chain[^1].Index}: {s1Confirmed} transactions");
            Console.WriteLine($"  Balances -> Alice: {chain1.GetBalance(aliceWallet.Address):F2} | Bob: {chain1.GetBalance(bobWallet.Address):F2} | Charlie (miner): {chain1.GetBalance(charlieWallet.Address):F2}");
            Console.WriteLine($"  Is Chain valid? {chain1.IsChainValid()}");
            Console.ResetColor();

            // --- SCENARIO 2 ---
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Scenario 2] Two transactions exceeding available balance (50) -> 2nd rejected");
            Console.ResetColor();
            var chain2 = new BlockChain(3, miningReward: 50m);
            chain2.MineBlock(aliceWallet.Address);
            Console.WriteLine($"Initial balance -> Alice: {chain2.GetBalance(aliceWallet.Address):F2}");

            var s2Tx1 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 30m, 5m, aliceWallet);
            var (s2Ok1, s2Err1) = chain2.AddTransactionToMempool(s2Tx1);
            Console.ForegroundColor = s2Ok1 ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine($"  Tx1 (30 + 5 fee = 35): {(s2Ok1 ? "Accepted" : $"Rejected ({s2Err1})")}");
            Console.ResetColor();

            var s2Tx2 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 20m, 5m, aliceWallet);
            var (s2Ok2, s2Err2) = chain2.AddTransactionToMempool(s2Tx2);
            Console.ForegroundColor = !s2Ok2 ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine($"  Tx2 (20 + 5 fee = 25): {(s2Ok2 ? "Accepted" : $"Rejected -> {s2Err2}")}");
            Console.ResetColor();

            chain2.MineBlock(charlieWallet.Address);
            Console.WriteLine($"  Balances after mining by Charlie -> Alice: {chain2.GetBalance(aliceWallet.Address):F2} | Bob: {chain2.GetBalance(bobWallet.Address):F2} | Charlie: {chain2.GetBalance(charlieWallet.Address):F2}");

            // --- SCENARIO 3 ---
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Scenario 3] Alice (50) sends 40 with fee 2 -> mined by Charlie -> confirmed in block");
            Console.ResetColor();
            var chain3 = new BlockChain(3, miningReward: 50m);
            chain3.MineBlock(aliceWallet.Address);
            Console.WriteLine($"Initial balance -> Alice: {chain3.GetBalance(aliceWallet.Address):F2}");

            var s3Tx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 40m, 2m, aliceWallet);
            var (s3Ok, s3Err) = chain3.AddTransactionToMempool(s3Tx);
            Console.WriteLine($"  Tx (40 + 2 fee = 42): {(s3Ok ? "Accepted" : $"Rejected ({s3Err})")}");

            chain3.MineBlock(charlieWallet.Address);
            bool s3InBlock = chain3.Chain[^1].Transactions.Any(t => t.Id == s3Tx.Id);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"  Transaction #{s3Tx.Id} included in block #{chain3.Chain[^1].Index}: {s3InBlock}");
            Console.WriteLine($"  Balances -> Alice: {chain3.GetBalance(aliceWallet.Address):F2} | Bob: {chain3.GetBalance(bobWallet.Address):F2} | Charlie (miner): {chain3.GetBalance(charlieWallet.Address):F2}");
            Console.WriteLine($"  Is Chain valid? {chain3.IsChainValid()}");
            Console.ResetColor();
            break;
        }
        case "15":
        {
            if (ticketOrderService.Orders.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Замовлень на квитки ще немає.");
                Console.ResetColor();
                Console.Write("Створити нове замовлення зараз? (y/n, або запустіть пункт 16 для повного демо): ");
                var createChoice = Console.ReadLine()?.Trim();
                if (!string.Equals(createChoice, "y", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                Console.Write("Покупець (Enter = Alice): ");
                string buyerName = Console.ReadLine()?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(buyerName)) buyerName = "Alice";
                var buyerWallet = GetOrCreateWallet(buyerName);

                Console.Write("Назва концерту (Enter = Rock Concert 2026): ");
                string concertName = Console.ReadLine()?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(concertName)) concertName = "Rock Concert 2026";

                Console.Write("Ціна квитка (Enter = 25): ");
                string priceRaw = Console.ReadLine()?.Trim() ?? "";
                decimal price = decimal.TryParse(priceRaw, out decimal parsedPrice) ? parsedPrice : 25m;

                Console.Write("Комісія Fee (Enter = 2): ");
                string feeRaw = Console.ReadLine()?.Trim() ?? "";
                decimal fee = decimal.TryParse(feeRaw, out decimal parsedFee) ? parsedFee : 2m;

                try
                {
                    var tx = transactionService.CreateTransaction(
                        buyerWallet.Address,
                        ticketOfficeWallet.Address,
                        price,
                        fee,
                        buyerWallet);
                    var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                    if (!ok)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"[Помилка оплати] {err}");
                        Console.ResetColor();
                        break;
                    }

                    var order = ticketOrderService.CreateOrder(
                        concertName,
                        buyerWallet.Name,
                        buyerWallet.Address,
                        ticketOfficeWallet.Address,
                        price,
                        fee,
                        tx.Id);

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"Створено замовлення #{order.OrderId} (Tx ID: #{tx.Id}) та додано платіж до мемпулу.");
                    Console.ResetColor();
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Error] {ex.Message}");
                    Console.ResetColor();
                    break;
                }
            }

            var checkResults = ticketOrderService.CheckAllOrders(blockChainService);
            displayService.DisplayTicketOrderCheckResults(checkResults);
            break;
        }
        case "16":
        {
            const string concertName = "Rock Concert 2026";
            const decimal ticketPrice = 25m;
            const decimal ticketFee = 2m;

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("======================================================================");
            Console.WriteLine("     ДЕМО: КАСА КВИТКІВ НА КОНЦЕРТ (2 ЗАМОВЛЕННЯ + ECONOMY AUDIT)");
            Console.WriteLine("======================================================================");
            Console.ResetColor();

            // 1. Забезпечуємо баланс покупця Alice (якщо монет недостатньо — майнимо початковий блок)
            decimal requiredForTwoOrders = (ticketPrice + ticketFee) * 2;
            if (blockChainService.GetBalance(aliceWallet.Address) < requiredForTwoOrders)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"\n[Крок 1] Поповнюємо баланс покупця Alice (майнимо початковий блок)...");
                Console.ResetColor();
                blockChainService.MineBlock(aliceWallet.Address);
            }
            Console.WriteLine($"Початковий баланс Alice: {blockChainService.GetBalance(aliceWallet.Address):F2} монет.");

            // 2. Створюємо Замовлення #1 та додаємо платіж у мемпул
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"\n[Крок 2] Створюємо Замовлення #1 ({concertName}, ціна: {ticketPrice:F2}, комісія: {ticketFee:F2}) -> платіж у мемпул...");
            Console.ResetColor();
            var tx1 = transactionService.CreateTransaction(
                aliceWallet.Address,
                ticketOfficeWallet.Address,
                ticketPrice,
                ticketFee,
                aliceWallet);
            var (ok1, err1) = blockChainService.AddTransactionToMempool(tx1);
            if (!ok1)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Помилка додавання платежу #1: {err1}");
                Console.ResetColor();
                break;
            }
            var order1 = ticketOrderService.CreateOrder(
                concertName,
                aliceWallet.Name,
                aliceWallet.Address,
                ticketOfficeWallet.Address,
                ticketPrice,
                ticketFee,
                tx1.Id);
            Console.WriteLine($"  Збережено Замовлення #{order1.OrderId} -> Payment Tx ID: #{order1.PaymentTransactionId}");

            // Перевіряємо Замовлення #1 поки платіж у мемпулі
            var checkOrder1Pending = new List<TicketOrderService.TicketOrderCheckResult>
            {
                ticketOrderService.CheckOrder(order1, blockChainService)
            };
            displayService.DisplayTicketOrderCheckResults(
                checkOrder1Pending,
                "ПЕРЕВІРКА ЗАМОВЛЕННЯ #1 (ПЛАТІЖ У МЕМПУЛІ)");

            // 3. Підтверджуємо перший платіж (майнер Charlie)
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 3] Підтверджуємо перший платіж (майнер Charlie майнить блок)...");
            Console.ResetColor();
            blockChainService.MineBlock(charlieWallet.Address);

            // 4. Створюємо Замовлення #2 за ТАКОЮ САМОЮ ціною та додаємо платіж до мемпулу
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"\n[Крок 4] Створюємо Замовлення #2 за такою самою ціною ({ticketPrice:F2}, комісія: {ticketFee:F2}) -> платіж у мемпул...");
            Console.ResetColor();
            var tx2 = transactionService.CreateTransaction(
                aliceWallet.Address,
                ticketOfficeWallet.Address,
                ticketPrice,
                ticketFee,
                aliceWallet);
            var (ok2, err2) = blockChainService.AddTransactionToMempool(tx2);
            if (!ok2)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Помилка додавання платежу #2: {err2}");
                Console.ResetColor();
                break;
            }
            var order2 = ticketOrderService.CreateOrder(
                concertName,
                aliceWallet.Name,
                aliceWallet.Address,
                ticketOfficeWallet.Address,
                ticketPrice,
                ticketFee,
                tx2.Id);
            Console.WriteLine($"  Збережено Замовлення #{order2.OrderId} -> Payment Tx ID: #{order2.PaymentTransactionId}");

            // 5. Перевірка ОБОХ замовлень ДО підтвердження другого платежу
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 5] Пункт «Перевірити замовлення» ДО підтвердження другого платежу (каса має видати 1 квиток):");
            Console.ResetColor();
            var beforeSecondConfirm = new List<TicketOrderService.TicketOrderCheckResult>
            {
                ticketOrderService.CheckOrder(order1, blockChainService),
                ticketOrderService.CheckOrder(order2, blockChainService)
            };
            displayService.DisplayTicketOrderCheckResults(
                beforeSecondConfirm,
                "ОБИДВА ЗАМОВЛЕННЯ ДО ПІДТВЕРДЖЕННЯ ДРУГОГО ПЛАТЕЖУ");

            // 6. Підтверджуємо другий платіж (майнер Charlie)
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 6] Підтверджуємо другий платіж (майнер Charlie майнить блок)...");
            Console.ResetColor();
            blockChainService.MineBlock(charlieWallet.Address);

            // 7. Перевірка ОБОХ замовлень ПІСЛЯ підтвердження другого платежу
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 7] Пункт «Перевірити замовлення» ПІСЛЯ підтвердження другого платежу (кожне замовлення має свій номер):");
            Console.ResetColor();
            var afterSecondConfirm = new List<TicketOrderService.TicketOrderCheckResult>
            {
                ticketOrderService.CheckOrder(order1, blockChainService),
                ticketOrderService.CheckOrder(order2, blockChainService)
            };
            displayService.DisplayTicketOrderCheckResults(
                afterSecondConfirm,
                "ОБИДВА ЗАМОВЛЕННЯ ПІСЛЯ ПІДТВЕРДЖЕННЯ ДРУГОГО ПЛАТЕЖУ");

            // 8. Повторна перевірка — номери квитків залишаються тими самими
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 8] Повторна перевірка обох замовлень (номери квитків мають залишитися тими самими):");
            Console.ResetColor();
            var recheckResults = new List<TicketOrderService.TicketOrderCheckResult>
            {
                ticketOrderService.CheckOrder(order1, blockChainService),
                ticketOrderService.CheckOrder(order2, blockChainService)
            };
            displayService.DisplayTicketOrderCheckResults(
                recheckResults,
                "ПОВТОРНА ПЕРЕВІРКА ЗАМОВЛЕНЬ (ІДЕМПОТЕНТНІСТЬ НОМЕРІВ КВИТКІВ)");

            // 9. Economy Audit + пояснення, куди пішли комісії
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 9] Запускаємо Economy Audit:");
            Console.ResetColor();
            displayService.DisplayEconomyAudit(blockChainService, wallets.Values);
            displayService.DisplayFeeExplanation(blockChainService, wallets.Values);
            break;
        }
        case "17":
        {
            string Short(string h) => h.Length > 8 ? h[..8] : h;
            foreach (int maxTx in new[] { 4, 2, 1 })
            {
                var chain = new BlockChain(2, maxTx);
                var txs = new List<Transactions>();
                for (int i = 1; i < maxTx; i++) // maxTx-1 звичайних + 1 coinbase = maxTx у блоці
                    txs.Add(transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, i, 0.1m, aliceWallet));
                chain.AddBlock(txs, aliceWallet.Address, false); // coinbase додається автоматично
                var block = chain.Chain[^1];
                var ms = chain.MerkleService;

                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"\n===== maxTransactionsPerBlock = {maxTx} (транзакцій у блоці: {block.Transactions.Count}) =====");
                Console.ResetColor();
                var levels = ms.BuildTreeLevels(block.Transactions);
                for (int l = levels.Count - 1; l >= 0; l--)
                    Console.WriteLine($"  Рівень {l} {(l == levels.Count - 1 ? "(корінь)" : l == 0 ? "(листки)" : "")}: " + string.Join("  ", levels[l].Select(Short)));
                Console.WriteLine($"  MerkleRoot: {Short(block.MerkleRoot)}...  Висота дерева: {levels.Count - 1}");
                for (int i = 0; i < block.Transactions.Count; i++)
                {
                    var proof = ms.BuildProof(block.Transactions, i);
                    bool ok = ms.VerifyProof(ms.HashTransaction(block.Transactions[i]), proof, block.MerkleRoot);
                    string steps = proof.Count == 0 ? "(порожній)" : string.Join(" ", proof.Select(p => $"{(p.IsLeft ? "L" : "R")}:{Short(p.Hash)}"));
                    Console.WriteLine($"  Tx #{block.Transactions[i].Id}: довжина доказу = {proof.Count} {steps} -> {(ok ? "OK" : "FAIL")}");
                }
                if (maxTx == 1)
                    Console.WriteLine("  => Єдиний листок і є коренем: хеш транзакції == MerkleRoot, тож доказ порожній, а перевірка = просте порівняння.");
            }
            break;
        }
        case "18":
        {
            Console.Write("Transaction Id: ");
            string txId = Console.ReadLine()?.Trim() ?? "";
            bool found = blockChainService.VerifyTransactionInChain(txId);
            Console.WriteLine(found ? $"[Merkle] Транзакція {txId} є в блоці, доказ коректний." : $"[Merkle] Транзакцію {txId} не знайдено або доказ невірний.");
            break;
        }
        case "19":
        {
            if (p2pService == null)
            {
                Console.Write("Введіть порт свого вузла (наприклад, 5001): ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int port) && port > 0)
                {
                    p2pService = new P2pService(blockChainService, port);
                    storage = new NodeStorageService(Path.Combine("data", $"node_{port}"));
                    p2pService.OnStateChanged += SaveAllState;
                    p2pService.StartListening();
                    Console.WriteLine($"[P2P] Вузол запущено на порту {port}.");
                }
                else
                {
                    Console.WriteLine("[P2P] Невірний порт.");
                    break;
                }
            }

            Console.WriteLine($"[P2P] Поточний вузол: порт {p2pService.Port}, пірів: {p2pService.Peers.Count}");
            foreach (var peer in p2pService.Peers)
            {
                Console.WriteLine($"  - {peer.Ip}:{peer.Port}");
            }

            Console.Write("Додати піра? Введіть IP (Enter = 127.0.0.1, 'n' = пропустити): ");
            var peerIp = Console.ReadLine()?.Trim() ?? "";
            if (!peerIp.Equals("n", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(peerIp)) peerIp = "127.0.0.1";
                Console.Write("Введіть порт піра: ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int peerPort) && peerPort > 0)
                {
                    await p2pService.ConnectToSeedNodeAsync(peerIp, peerPort);
                    SaveAllState();
                    Console.WriteLine($"[P2P] Підключено до {peerIp}:{peerPort}. Пірів: {p2pService.Peers.Count}");
                }
            }
            break;
        }
        case "20":
        {
            Console.WriteLine("=== [P2P Demo] Запуск двох локальних вузлів по TCP ===");
            var nodeAChain = new BlockChain(difficulty: 3);
            var nodeBChain = new BlockChain(difficulty: 3);

            int portA = 15001;
            int portB = 15002;
            var nodeAP2p = new P2pService(nodeAChain, portA);
            var nodeBP2p = new P2pService(nodeBChain, portB);

            try
            {
                nodeAP2p.StartListening();
                nodeBP2p.StartListening();
                nodeAP2p.AddPeer("127.0.0.1", portB);
                nodeBP2p.AddPeer("127.0.0.1", portA);

                Console.WriteLine($"Node A (port {portA}) Genesis: {nodeAChain.Chain[0].Hash[..12]}...");
                Console.WriteLine($"Node B (port {portB}) Genesis: {nodeBChain.Chain[0].Hash[..12]}...");

                var minedBlock1 = nodeAChain.MineBlock(aliceWallet.Address);
                Console.WriteLine($"Node A замайнив Block #{minedBlock1.Index} -> розсилаємо через SendBroadcastAsync...");
                await nodeAP2p.SendBroadcastAsync("Block", minedBlock1);
                await Task.Delay(300);

                Console.WriteLine($"Node A Chain.Count = {nodeAChain.Chain.Count}, Node B Chain.Count = {nodeBChain.Chain.Count}");
                Console.WriteLine($"Node B IsChainValid = {nodeBChain.IsChainValid()}");

                // Перевіряємо автоматичне поширення транзакції A -> B до майнінгу.
                var txA = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 25m, 1m, aliceWallet);
                var txAResult = nodeAChain.AddTransactionToMempool(txA);
                Console.WriteLine($"Node A: Transaction TxId={txA.Id} added to mempool: {txAResult.isValid}");
                await nodeAP2p.SendBroadcastAsync("Transaction", txA);
                await Task.Delay(300);
                bool txAOnB = nodeBChain.Mempool.Pending.Any(t => t.Id == txA.Id);
                Console.WriteLine($"Node B: Transaction TxId={txA.Id} in mempool before mining: {txAOnB} (Count: {nodeBChain.Mempool.Count})");

                var minedBlock2 = nodeAChain.MineBlock(charlieWallet.Address);
                await nodeAP2p.SendBroadcastAsync("Block", minedBlock2);
                await Task.Delay(300);

                Console.WriteLine($"Після отримання Block #2: Node B Chain.Count = {nodeBChain.Chain.Count}, Node B Mempool.Count = {nodeBChain.Mempool.Count}");
                Console.WriteLine($"Node B баланс Alice = {nodeBChain.GetBalance(aliceWallet.Address)}, Bob = {nodeBChain.GetBalance(bobWallet.Address)}, Charlie = {nodeBChain.GetBalance(charlieWallet.Address)}");
                Console.WriteLine($"Node B IsChainValid = {nodeBChain.IsChainValid()}");

                // Перевіряємо зворотний напрямок B -> A після синхронізації першого блоку.
                var txB = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10m, 1m, aliceWallet);
                var txBResult = nodeBChain.AddTransactionToMempool(txB);
                Console.WriteLine($"Node B: Transaction TxId={txB.Id} added to mempool: {txBResult.isValid}");
                await nodeBP2p.SendBroadcastAsync("Transaction", txB);
                await Task.Delay(300);
                bool txBOnA = nodeAChain.Mempool.Pending.Any(t => t.Id == txB.Id);
                Console.WriteLine($"Node A: Transaction TxId={txB.Id} in mempool before mining: {txBOnA} (Count: {nodeAChain.Mempool.Count})");
            }
            finally
            {
                nodeAP2p.StopListening();
                nodeBP2p.StopListening();
            }
            break;
        }
        case "21":
        {
            if (p2pService == null)
            {
                Console.WriteLine("[P2P] P2P-вузол не запущений. Налаштуйте його через пункт 19 або при старті.");
                break;
            }

            if (p2pService.Peers.Count == 0)
            {
                Console.WriteLine("[P2P] Немає зареєстрованих пірів. Додайте піра через пункт 19.");
                break;
            }

            Console.WriteLine($"=== Check Peers (PING -> PONG, timeout 3000 ms) | Вузол: {p2pService.Port} ===");
            var results = await p2pService.CheckPeersAsync(3000);
            foreach (var (peer, isOnline, latencyMs) in results)
            {
                if (isOnline)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"  {peer,-22} | ONLINE  | {latencyMs} ms");
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"  {peer,-22} | OFFLINE | {latencyMs} ms (timeout/unreachable)");
                }
                Console.ResetColor();
            }
            break;
        }
        case "22":
        {
            Console.WriteLine("1. Create wallet");
            Console.WriteLine("2. Select active wallet");
            Console.Write("Choice: ");
            var wChoice = Console.ReadLine()?.Trim();

            if (wChoice == "1")
            {
                Console.Write("Name: ");
                var newName = Console.ReadLine()?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(newName) && !wallets.ContainsKey(newName))
                {
                    var created = walletService.CreateWallet(newName);
                    wallets[newName] = created;
                    SaveAllState();
                    Console.WriteLine($"Created: {created.Name} ({created.Address})");
                }
                else
                {
                    Console.WriteLine("Invalid or duplicate name.");
                }
            }
            else if (wChoice == "2")
            {
                var list = wallets.Values.ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    string mark = string.Equals(list[i].Address, activeWallet.Address, StringComparison.OrdinalIgnoreCase) ? " *" : "";
                    Console.WriteLine($"{i + 1}. {list[i].Name}{mark}");
                }
                Console.Write("Number: ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int idx) && idx >= 1 && idx <= list.Count)
                {
                    activeWallet = list[idx - 1];
                    SaveAllState();
                    Console.WriteLine($"Active: {activeWallet.Name}");
                }
            }
            break;
        }
        case "23":
        {
            Console.WriteLine("1. Search transaction by ID (local)");
            Console.WriteLine("2. Request & verify Merkle Proof from peer (P2P)");
            Console.Write("Choice: ");
            var eChoice = Console.ReadLine()?.Trim();

            if (eChoice == "1")
            {
                Console.Write("TxId: ");
                if (!int.TryParse(Console.ReadLine()?.Trim(), out int txId))
                {
                    Console.WriteLine("Invalid TxId.");
                    break;
                }

                var (status, tx, block, confirmations) = blockChainService.SearchTransactionById(txId);
                if (status == "NotFound" || tx == null)
                {
                    Console.WriteLine($"Transaction #{txId}: Not Found.");
                }
                else if (status == "InMempool")
                {
                    Console.WriteLine($"Transaction #{tx.Id} | Status: Pending (Mempool) | Confirmations: 0");
                    Console.WriteLine($"  From: {tx.From} -> To: {tx.To} | Amount: {tx.Amount} | Fee: {tx.Fee}");
                }
                else if (block != null)
                {
                    Console.WriteLine($"Transaction #{tx.Id} | Status: Confirmed | Block: #{block.Index} | Confirmations: {confirmations}");
                    Console.WriteLine($"  From: {tx.From} -> To: {tx.To} | Amount: {tx.Amount} | Fee: {tx.Fee}");

                    var merkleService = new MerkleService();
                    int txIndex = block.Transactions.FindIndex(t => t.Id == tx.Id);
                    var proof = merkleService.BuildProof(block.Transactions, txIndex);
                    string txHash = merkleService.HashTransaction(tx);
                    bool valid = merkleService.VerifyProof(txHash, proof, block.MerkleRoot);
                    Console.WriteLine($"  Merkle Root: {block.MerkleRoot}");
                    Console.WriteLine($"  Proof steps ({proof.Count}):");
                    for (int i = 0; i < proof.Count; i++)
                    {
                        string side = proof[i].IsLeft ? "LEFT" : "RIGHT";
                        Console.WriteLine($"    [{i}] {side}: {proof[i].Hash}");
                    }
                    Console.WriteLine($"  Local Proof Valid: {valid}");
                }
            }
            else if (eChoice == "2")
            {
                if (p2pService == null)
                {
                    Console.WriteLine("P2P is not running.");
                    break;
                }

                Console.Write("TxId: ");
                if (!int.TryParse(Console.ReadLine()?.Trim(), out int txId))
                {
                    Console.WriteLine("Invalid TxId.");
                    break;
                }

                Console.Write("Peer IP (Enter = 127.0.0.1): ");
                var peerIp = Console.ReadLine()?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(peerIp)) peerIp = "127.0.0.1";

                Console.Write("Peer Port: ");
                if (!int.TryParse(Console.ReadLine()?.Trim(), out int peerPort) || peerPort <= 0)
                {
                    Console.WriteLine("Invalid port.");
                    break;
                }

                var proofResp = await p2pService.RequestMerkleProofAsync(txId, peerIp, peerPort);
                if (proofResp == null)
                {
                    Console.WriteLine("No response from peer.");
                    break;
                }

                if (proofResp.Status == "NotFound")
                {
                    Console.WriteLine($"Peer reported: Transaction #{txId} not found.");
                    break;
                }

                if (proofResp.Status == "InMempool")
                {
                    Console.WriteLine($"Peer reported: Transaction #{txId} is in Mempool (not yet in a block, no Merkle Proof).");
                    break;
                }

                if (proofResp.Transaction == null || proofResp.Proof == null || proofResp.BlockIndex == null)
                {
                    Console.WriteLine("Incomplete proof response.");
                    break;
                }

                var localBlock = blockChainService.Chain.FirstOrDefault(b => b.Index == proofResp.BlockIndex.Value);
                if (localBlock == null)
                {
                    Console.WriteLine($"Block #{proofResp.BlockIndex.Value} is missing in local blockchain. Cannot verify Merkle Proof.");
                    break;
                }

                if (!string.IsNullOrEmpty(proofResp.BlockHash) && localBlock.Hash != proofResp.BlockHash)
                {
                    Console.WriteLine($"Block #{proofResp.BlockIndex.Value} hash mismatch with local chain. Cannot trust Merkle Proof.");
                    break;
                }

                var merkleService = new MerkleService();
                string txHash = merkleService.HashTransaction(proofResp.Transaction);
                bool isValid = merkleService.VerifyProof(txHash, proofResp.Proof, localBlock.MerkleRoot);
                Console.WriteLine($"Received Merkle Proof for Tx #{proofResp.Transaction.Id} in Block #{proofResp.BlockIndex.Value} ({proofResp.Proof.Count} steps).");
                Console.WriteLine($"Independent Verification against local MerkleRoot: {(isValid ? "VALID" : "INVALID")}");
            }
            break;
        }
        case "0":
            SaveAllState();
            p2pService?.StopListening();
            return;
        default:
            Console.WriteLine("Invalid option. Please try again.");
            break;
    }
}

#if false // Старе меню (закоментовано для показу Mempool викладачу)
var tempListTransactions = new List<Transactions>();

(string From, string To, decimal Amount)[] sampleTransfers =
{
    ("Alex", "Bob", 100m),
    ("Bob", "Charlie", 50m),
    ("Charlie", "Dave", 25m),
    ("Dave", "Eve", 10m),
    ("Eve", "Frank", 5m),
    ("Frank", "Alex", 15m)
};
int txCounter = 0;

void PrintTransactionInfo(Transactions tx, string label = "Транзакція")
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine($"[{label}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To}");
    Console.ResetColor();
}

Task? backgroundMiningTask = null;

bool running = true;
while (running)
{
    string bgStatus = backgroundMiningTask != null && !backgroundMiningTask.IsCompleted
        ? "Виконується у фоні..."
        : "Немає активних задач";

    Console.WriteLine($"\n=== Меню Блокчейну [Режим: {blockChainService.GetMiningMode()} | Фоновий майнінг: {bgStatus}] ===");
    Console.WriteLine("1. Додати 1 блок (автоматичні дані)");
    Console.WriteLine("2. Додати 8 блоків підряд (автоматичні дані)");
    Console.WriteLine("3. Показати весь ланцюжок");
    Console.WriteLine("4. Перевірити валідність та знайти пошкоджений блок");
    Console.WriteLine("5. Пошкодити дані у блоці #2");
    Console.WriteLine("6. Показати історію складності");
    Console.WriteLine("7. Спробувати приховати підробку блоку #2 (перерахувати Hash)");
    Console.WriteLine("8. Замайнити блок");
    Console.WriteLine("9. Створити транзакцію");
    Console.WriteLine("10. Показати транзакції");
    Console.WriteLine("11. Пошук за id транзакції");
    Console.WriteLine("12. Пошук за ім'ям ");
    Console.WriteLine("13. Тест перевірки транзакцій перед майнінгом");
    Console.WriteLine("14. Порівняти 4 режими майнінгу (CPU 1-потік / CPU потоки / GPU / GPU потоки)");
    Console.WriteLine("15. Асинхронний майнінг у фоні (програма залишається доступною)");
    Console.WriteLine("16. Змінити режим майнінгу (CPU / CPU Multi / GPU / GPU Multi)");
    Console.WriteLine("17. [ДЗ #3] Власний Blockchain (5 блоків із транзакціями + Explorer + IsValid)");
    Console.WriteLine("18. [ДЗ #3] Blockchain Explorer (пошук блоку за Index або текстом у транзакціях)");
    Console.WriteLine("19. [ДЗ #3] Перевірка безпеки IsValid() та тест підробки блоку #2");
    Console.WriteLine("20. [ДЗ #4] Blockchain Audit (повна перевірка + звіт + тест зміни Amount)");
    Console.WriteLine("21. [ДЗ #4] Запустити AuditBlockchain() для поточного ланцюга");
    Console.WriteLine("22. [Гаманці] Додати підписану транзакцію (Alice -> Bob, 10) та показати гаманці");
    Console.WriteLine("23. [ДЗ #5] Цифровий підпис ECDSA: повний приклад + підробка суми + підпис чужим гаманцем");
    Console.WriteLine("24. Баланс гаманців");
    Console.WriteLine("25. Вивести транзакції гаманця");
    Console.WriteLine("26. [ДЗ #6] Халвінг винагороди майнера (GetCurrentReward() — зменшення вдвічі кожні 5 блоків)");
    Console.WriteLine("27. [Mempool] Додати транзакцію до мемпулу");
    Console.WriteLine("28. [Mempool] Показати мемпул (DisplayMempool)");
    Console.WriteLine("29. [Mempool] Замайнити блок із мемпулу (MineBlock)");
    Console.WriteLine("0. Вихід");
    Console.Write("Оберіть дію: ");

    var choice = Console.ReadLine()?.Trim();
    Console.WriteLine();

    switch (choice)
    {
        case "1":
        {
            var sample = sampleTransfers[txCounter % sampleTransfers.Length];
            txCounter++;
            var fromWallet = GetOrCreateWallet(sample.From);
            var toWallet = GetOrCreateWallet(sample.To);
            var tx = transactionService.CreateTransaction(fromWallet.Address, toWallet.Address, sample.Amount, fromWallet);
            PrintTransactionInfo(tx, "Авто-транзакція");
            blockChainService.AddBlock(new List<Transactions> { tx });
            break;
        }
        case "2":
        {
            for (int i = 0; i < 8; i++)
            {
                var sample = sampleTransfers[txCounter % sampleTransfers.Length];
                txCounter++;
                var fromWallet = GetOrCreateWallet(sample.From);
                var toWallet = GetOrCreateWallet(sample.To);
                var tx = transactionService.CreateTransaction(fromWallet.Address, toWallet.Address, sample.Amount, fromWallet);
                PrintTransactionInfo(tx, $"Авто-транзакція #{i + 1}");
                blockChainService.AddBlock(new List<Transactions> { tx });
            }
            break;
        }
        case "3":
        {
            displayService.DisplayChain(blockChainService);
            break;
        }
        case "4":
        {
            var isValid = blockChainService.IsChainValid();
            Console.WriteLine(isValid ? "Blockchain is valid." : "Blockchain is not valid.");
            blockChainService.FindFirstInvalidBlock();
            break;
        }
        case "5":
        {
            if (blockChainService.Chain.Count > 2)
            {
                if (blockChainService.Chain[2].Transactions.Count > 0)
                {
                    var targetTx = blockChainService.Chain[2].Transactions[0];
                    targetTx.Amount = 1000000m;
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Злом] Транзакцію у блоці #2 змінено: {targetTx.From} -> {targetTx.To} | Сума: {targetTx.Amount}");
                    Console.ResetColor();
                }
                else
                {
                    var fakeTx = new Transactions("Hacker", "Hacker", 1000000m);
                    blockChainService.Chain[2].Transactions.Add(fakeTx);
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Злом] У блок #2 додано підроблену транзакцію: {fakeTx.From} -> {fakeTx.To} | Сума: {fakeTx.Amount}");
                    Console.ResetColor();
                }
                blockChainService.FindFirstInvalidBlock();
            }
            else
            {
                Console.WriteLine("Спочатку додайте хоча б 2 блоки.");
            }
            break;
        }
        case "6":
        {
            blockChainService.PrintDifficultyHistory();
            break;
        }
        case "7":
        {
            if (blockChainService.Chain.Count > 2)
            {
                blockChainService.RecalculateBlockHashManually(2);
                Console.WriteLine($"Хеш блоку #2 вручну перераховано без майнінгу: {blockChainService.Chain[2].Hash}");
                blockChainService.FindFirstInvalidBlock();
            }
            else
            {
                Console.WriteLine("Спочатку додайте хоча б 2 блоки.");
            }
            break;
        }
        case "8":
        {
            decimal currentReward = blockChainService.GetCurrentReward();
            Console.Write($"Хто майнить блок (ім'я гаманця для нагороди +{currentReward}, Enter = Alice): ");
            string minerName = Console.ReadLine()?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(minerName))
            {
                minerName = "Alice";
            }
            var minerWallet = GetOrCreateWallet(minerName);

            if (tempListTransactions.Count > 0)
            {
                Console.WriteLine($"Майнінг блоку ({tempListTransactions.Count} транзакцій) | Майнер: {minerWallet.Name} ({minerWallet.Address}) | Поточна нагорода: {currentReward}:");
                foreach (var tx in tempListTransactions)
                {
                    PrintTransactionInfo(tx);
                }
            }
            else
            {
                Console.WriteLine($"Майнінг блоку без транзакцій (лише Coinbase-нагорода +{currentReward} для {minerWallet.Name})...");
            }

            int blocksBefore = blockChainService.Chain.Count;
            blockChainService.AddBlock(tempListTransactions, minerWallet.Address);
            if (blockChainService.Chain.Count > blocksBefore)
            {
                tempListTransactions.Clear();
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[Нагорода] {minerWallet.Name} отримав(ла) +{currentReward}. Поточний баланс: {blockChainService.GetBalance(minerWallet.Address):F2} | Наступна нагорода: {blockChainService.GetCurrentReward()}");
                Console.ResetColor();
            }
            break;
        }
        case "9":
        {
            Console.Write("Від кого (ім'я гаманця, напр. Alice / Bob / Charlie): ");
            string fromName = Console.ReadLine()?.Trim() ?? string.Empty;

            Console.Write("Кому (ім'я гаманця, напр. Bob / Charlie / Alice): ");
            string toName = Console.ReadLine()?.Trim() ?? string.Empty;

            Console.Write("Скільки: ");
            string? amountInput = Console.ReadLine();

            if (!decimal.TryParse(amountInput, out decimal amount))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[Помилка] Невірний формат суми.");
                Console.ResetColor();
                break;
            }

            try
            {
                var fromWallet = GetOrCreateWallet(fromName);
                var toWallet = GetOrCreateWallet(toName);
                var newTx = transactionService.CreateTransaction(fromWallet.Address, toWallet.Address, amount, fromWallet);

                var (hasBalance, balanceError) = transactionService.ValidateBalance(
                    newTx,
                    blockChainService.GetAllTransactions(),
                    tempListTransactions);

                if (!hasBalance)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Відхилено] {balanceError}");
                    Console.ResetColor();
                    break;
                }

                tempListTransactions.Add(newTx);
                PrintTransactionInfo(newTx, "Нова підписана транзакція");
            }
            catch (ArgumentException ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Помилка] {ex.Message}");
                Console.ResetColor();
            }
            break;
        }
        case "10":
        {
            displayService.DisplayTransactions(blockChainService, tempListTransactions);
            break;
        }
        case "11":
        {
            Console.Write("Введіть ID транзакції для пошуку: ");
            string? idInput = Console.ReadLine();
            if (int.TryParse(idInput, out int txId))
            {
                displayService.SearchTransactionById(blockChainService, tempListTransactions, txId);
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[Помилка] Невірний формат ID.");
                Console.ResetColor();
            }
            break;
        }
        case "12":
        {
            Console.Write("Введіть ім'я для пошуку транзакцій: ");
            string? nameInput = Console.ReadLine()?.Trim();
            if (!string.IsNullOrEmpty(nameInput))
            {
                Console.WriteLine($"1. Показати всі транзакції: {nameInput}");
                Console.WriteLine($"2. Показати всі транзакції де {nameInput} є відправником");
                Console.WriteLine($"3. Показати всі транзакції де {nameInput} є отримувачем");
                Console.Write("Оберіть опцію (1, 2 або 3): ");
                string? optionInput = Console.ReadLine()?.Trim();

                switch (optionInput)
                {
                    case "1":
                        displayService.SearchTransactionsByName(blockChainService, tempListTransactions, nameInput);
                        break;
                    case "2":
                        displayService.SearchTransactionsBySender(blockChainService, tempListTransactions, nameInput);
                        break;
                    case "3":
                        displayService.SearchTransactionsByRecipient(blockChainService, tempListTransactions, nameInput);
                        break;
                    default:
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("[Помилка] Невірна опція.");
                        Console.ResetColor();
                        break;
                }
            }
           
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[Помилка] Ім'я не може бути порожнім.");
                Console.ResetColor();
            }
            break;
        }
        case "13":
        {
            Console.WriteLine($"Кількість блоків ДО тестів: {blockChainService.Chain.Count}\n");

            // Тест 1: 5 транзакцій, де одна (4-та) має неправильну суму (-50)
            Console.WriteLine("--- Тест 1: 5 транзакцій, одна з неправильною сумою ---");
            var listWithInvalid = new List<Transactions>
            {
                transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10, aliceWallet),
                transactionService.CreateTransaction(bobWallet.Address, charlieWallet.Address, 20, bobWallet),
                transactionService.CreateTransaction(charlieWallet.Address, aliceWallet.Address, 30, charlieWallet),
                new Transactions(aliceWallet.Address, bobWallet.Address, -50, aliceWallet.PublicKey), // Невалідна сума!
                transactionService.CreateTransaction(bobWallet.Address, aliceWallet.Address, 40, bobWallet)
            };
            blockChainService.AddBlock(listWithInvalid);
            Console.WriteLine($"Кількість блоків після Тесту 1: {blockChainService.Chain.Count}\n");

            // Тест 2: Дублікат ID всередині одного нового блоку
            Console.WriteLine("--- Тест 2: Повторення ID всередині нового блоку ---");
            var tx1 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10, aliceWallet);
            var tx2 = transactionService.CreateTransaction(bobWallet.Address, charlieWallet.Address, 20, bobWallet);
            tx2.Id = tx1.Id; // Такий самий ID!
            blockChainService.AddBlock(new List<Transactions> { tx1, tx2 });
            Console.WriteLine($"Кількість блоків після Тесту 2: {blockChainService.Chain.Count}\n");

            // Тест 3: Транзакція з таким ID вже існує в Blockchain
            Console.WriteLine("--- Тест 3: Транзакція вже існує в Blockchain ---");
            var existingTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 100, aliceWallet);
            blockChainService.AddBlock(new List<Transactions> { existingTx }); // Спочатку додаємо легально
            Console.WriteLine($"Кількість блоків після успішного додавання: {blockChainService.Chain.Count}");

            // Тепер пробуємо додати новий блок з цією ж транзакцією
            blockChainService.AddBlock(new List<Transactions> { existingTx });
            Console.WriteLine($"Кількість блоків після спроби повторного додавання: {blockChainService.Chain.Count}");
            break;
        }
        case "14":
        {
            await blockChainService.CompareAllMiningModesAsync(5);
            break;
        }
        case "15":
        {
            if (backgroundMiningTask != null && !backgroundMiningTask.IsCompleted)
            {
                Console.WriteLine("[Async Mining] Фоновий майнінг вже виконується! Ви можете користуватися меню далі.");
                break;
            }

            var batchToMine = new List<Transactions>(tempListTransactions);
            tempListTransactions.Clear();

            int oldDiff = blockChainService.Difficulty;
            blockChainService.Difficulty = 5;
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("[Async Mining] Фоновий асинхронний майнінг запущено! Меню залишається доступним під час пошуку хешу.");
            Console.ResetColor();

            backgroundMiningTask = Task.Run(async () =>
            {
                await blockChainService.AddBlockAsync(batchToMine, MiningMode.CpuMultiThread);
                blockChainService.Difficulty = oldDiff;
                Console.ForegroundColor = ConsoleColor.Magenta;
                Console.WriteLine($"[Async Mining] Фоновий майнінг завершено! Додано блок #{blockChainService.Chain.Count - 1}.");
                Console.ResetColor();
            });
            break;
        }
        case "16":
        {
            Console.WriteLine("Оберіть режим майнінгу:");
            Console.WriteLine("1. Просто через процесор (CPU 1 потік)");
            Console.WriteLine("2. Через процесор з багатопоточністю (CPU 16 потоків)");
            Console.WriteLine("3. Через відеокарту (GPU 1 потік подачі)");
            Console.WriteLine("4. Через відеокарту з потоками (GPU 4 паралельні потоки/стріми)");
            Console.Write("Ваш вибір: ");
            string? mInput = Console.ReadLine()?.Trim();
            if (int.TryParse(mInput, out int mVal) && mVal >= 1 && mVal <= 4)
            {
                blockChainService.SetMiningMode((MiningMode)mVal);
                Console.WriteLine($"Режим майнінгу змінено на: {blockChainService.GetMiningMode()}");
            }
            else
            {
                Console.WriteLine("Невірний вибір режиму.");
            }
            break;
        }
        case "17":
        {
            var demoChain = new BlockChain(3);
            demoChain.SetMiningMode(blockChainService.GetMiningMode());

            var systemWallet = GetOrCreateWallet("System");
            var alexWallet = GetOrCreateWallet("Alex");
            var shopWallet = GetOrCreateWallet("Shop");
            var mariaWallet = GetOrCreateWallet("Maria");

            var demoTransactions = new[]
            {
                transactionService.CreateTransaction(systemWallet.Address, alexWallet.Address, 5000m, systemWallet),
                transactionService.CreateTransaction(alexWallet.Address, shopWallet.Address, 3200m, alexWallet),
                transactionService.CreateTransaction(alexWallet.Address, mariaWallet.Address, 1200m, alexWallet),
                transactionService.CreateTransaction(mariaWallet.Address, bobWallet.Address, 450m, mariaWallet),
                transactionService.CreateTransaction(bobWallet.Address, alexWallet.Address, 150m, bobWallet)
            };

            foreach (var tx in demoTransactions)
            {
                demoChain.AddBlock(new List<Transactions> { tx });
            }

            if (!Console.IsOutputRedirected) Console.Clear();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #3 — РІВЕНЬ 1: СТВОРЕННЯ ЛАНЦЮГА (5 БЛОКІВ ІЗ ТРАНЗАКЦІЯМИ)");
            Console.WriteLine("===========================================================================");
            Console.ResetColor();
            displayService.DisplayChain(demoChain);

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для переходу до Рівня 2 (Blockchain Explorer)...");
                Console.ReadLine();
                if (!Console.IsOutputRedirected) Console.Clear();
            }

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #3 — РІВЕНЬ 2: BLOCKCHAIN EXPLORER (ПОШУК ЗА INDEX ТА ТРАНЗАКЦІЯМИ)");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();
            displayService.SearchBlockByIndex(demoChain, 3);
            Console.WriteLine();
            displayService.SearchBlocksByTransactionText(demoChain, mariaWallet.Address);

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для переходу до Рівня 3 (Перевірка безпеки IsValid)...");
                Console.ReadLine();
                if (!Console.IsOutputRedirected) Console.Clear();
            }

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #3 — РІВЕНЬ 3: ПЕРЕВІРКА БЕЗПЕКИ IsValid() ТА ПІДРОБКА БЛОКУ #2");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("1) Перевірка цілісності оригінального ланцюга (IsValid()):");
            Console.ResetColor();
            demoChain.IsValid();

            var targetTx = demoChain.Chain[2].Transactions[0];
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("\n2) Втручання у дані: змінюємо транзакцію у блоці #2...");
            Console.WriteLine($"   Було:  {targetTx.From} -> {targetTx.To} ({targetTx.Amount})");
            targetTx.Amount = 999999m;
            Console.WriteLine($"   Стало: {targetTx.From} -> {targetTx.To} ({targetTx.Amount})");
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n3) Повторна перевірка цілісності після втручання (IsValid()):");
            Console.ResetColor();
            demoChain.IsValid();
            break;
        }
        case "18":
        {
            Console.WriteLine("=== Blockchain Explorer ===");
            Console.WriteLine("1. Пошук блоку за Index");
            Console.WriteLine("2. Пошук блоків за текстом у транзакціях");
            Console.Write("Оберіть режим пошуку (1 або 2): ");
            string? explorerChoice = Console.ReadLine()?.Trim();

            if (explorerChoice == "1")
            {
                Console.Write("Введіть Index блоку: ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int idx))
                {
                    displayService.SearchBlockByIndex(blockChainService, idx);
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[Помилка] Невірний формат Index.");
                    Console.ResetColor();
                }
            }
            else if (explorerChoice == "2")
            {
                Console.Write("Введіть текст для пошуку в транзакціях: ");
                string? query = Console.ReadLine()?.Trim();
                if (!string.IsNullOrWhiteSpace(query))
                {
                    displayService.SearchBlocksByTransactionText(blockChainService, query);
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[Помилка] Текст пошуку не може бути порожнім.");
                    Console.ResetColor();
                }
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[Помилка] Невірний вибір.");
                Console.ResetColor();
            }
            break;
        }
        case "19":
        {
            Console.WriteLine("Перевірка поточного ланцюга методом IsValid():");
            blockChainService.IsValid();

            if (blockChainService.Chain.Count > 2)
            {
                Console.Write("Змінити транзакцію у блоці #2 для перевірки безпеки? (y/n): ");
                string? ans = Console.ReadLine()?.Trim().ToLowerInvariant();
                if (ans == "y" || ans == "yes" || ans == "так" || ans == "д")
                {
                    if (blockChainService.Chain[2].Transactions.Count > 0)
                    {
                        var tx = blockChainService.Chain[2].Transactions[0];
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"[Злом] Стара сума у блоці #2: {tx.Amount}");
                        tx.Amount = 999999m;
                        Console.WriteLine($"[Злом] Нова сума у блоці #2:  {tx.Amount}");
                        Console.ResetColor();
                    }
                    else
                    {
                        blockChainService.Chain[2].Transactions.Add(new Transactions("Hacker", "Hacker", 999999m));
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("[Злом] У блок #2 додано підроблену транзакцію.");
                        Console.ResetColor();
                    }
                    blockChainService.IsValid();
                }
            }
            else
            {
                Console.WriteLine("Для тесту зміни 2-го блоку додайте хоча б 2 блоки.");
            }
            break;
        }
        case "20":
        {
            var auditChain = new BlockChain(3);
            auditChain.SetMiningMode(blockChainService.GetMiningMode());

            var alexWallet = GetOrCreateWallet("Alex");
            var shopWallet = GetOrCreateWallet("Shop");
            var mariaWallet = GetOrCreateWallet("Maria");
            var daveWallet = GetOrCreateWallet("Dave");

            var batch1 = new List<Transactions>
            {
                transactionService.CreateTransaction(alexWallet.Address, bobWallet.Address, 500m, alexWallet),
                transactionService.CreateTransaction(bobWallet.Address, mariaWallet.Address, 200m, bobWallet)
            };
            var batch2 = new List<Transactions>
            {
                transactionService.CreateTransaction(alexWallet.Address, shopWallet.Address, 1250m, alexWallet),
                transactionService.CreateTransaction(mariaWallet.Address, alexWallet.Address, 300m, mariaWallet)
            };
            var batch3 = new List<Transactions>
            {
                transactionService.CreateTransaction(alexWallet.Address, charlieWallet.Address, 450m, alexWallet)
            };
            var batch4 = new List<Transactions>
            {
                transactionService.CreateTransaction(charlieWallet.Address, daveWallet.Address, 150m, charlieWallet),
                transactionService.CreateTransaction(alexWallet.Address, daveWallet.Address, 100m, alexWallet)
            };

            auditChain.AddBlock(batch1);
            auditChain.AddBlock(batch2);
            auditChain.AddBlock(batch3);
            auditChain.AddBlock(batch4);

            if (!Console.IsOutputRedirected) Console.Clear();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #4 — BLOCKCHAIN AUDIT: ПЕРЕВІРКА ВАЛІДНОГО ЛАНЦЮГА ТА ЗВІТ");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();

            displayService.DisplayChain(auditChain);
            Console.WriteLine();
            auditChain.AuditBlockchain();

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для тесту підробки Amount у блоці #2 та повторного AuditBlockchain()...");
                Console.ReadLine();
                if (!Console.IsOutputRedirected) Console.Clear();
            }

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #4 — BLOCKCHAIN AUDIT: ТЕСТ ЗМІНИ AMOUNT В УЖЕ СТВОРЕНОМУ БЛОЦІ #2");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();

            var tamperedTx = auditChain.Chain[2].Transactions[0];
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[Втручання] Змінюємо Amount транзакції ID #{tamperedTx.Id} у блоці #2:");
            Console.WriteLine($"  Було:  {tamperedTx.From} -> {tamperedTx.To} | Amount = {tamperedTx.Amount:F2}");
            tamperedTx.Amount = 999999m;
            Console.WriteLine($"  Стало: {tamperedTx.From} -> {tamperedTx.To} | Amount = {tamperedTx.Amount:F2}\n");
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Запуск повторного AuditBlockchain() після підробки Amount:");
            Console.ResetColor();
            auditChain.AuditBlockchain();

            Console.WriteLine("\nДеталі пошкодженого блоку #2:");
            displayService.DisplayBlockDetails(auditChain.Chain[2]);
            break;
        }
        case "21":
        {
            blockChainService.AuditBlockchain();
            break;
        }
        case "22":
        {
            Console.WriteLine("=== Створені гаманці ===");
            foreach (var w in wallets.Values)
            {
                Console.WriteLine($"  {w.Name,-10} | Address: {w.Address} | PublicKey: {Convert.ToHexString(w.PublicKey)[..16]}...");
            }

            var signedTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10, aliceWallet);
            var (canSend, errMsg) = transactionService.ValidateBalance(signedTx, blockChainService.GetAllTransactions(), tempListTransactions);
            if (!canSend)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n[Відхилено] {errMsg}");
                Console.WriteLine("Підказка: спочатку замайніть блок (пункт 8) за Alice, щоб отримати +10 нагороди.");
                Console.ResetColor();
            }
            else
            {
                tempListTransactions.Add(signedTx);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"\n[OK] Додано підписану транзакцію: From {signedTx.From} To {signedTx.To} Amount {signedTx.Amount}");
                Console.WriteLine($"     Signature: {Convert.ToHexString(signedTx.Signature)[..24]}...");
                Console.ResetColor();
            }

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для повернення в меню...");
                Console.ReadLine();
            }
            break;
        }
        case "23":
        {
            var sigChain = new BlockChain(3);
            sigChain.SetMiningMode(blockChainService.GetMiningMode());

            if (!Console.IsOutputRedirected) Console.Clear();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #5 — РІВЕНЬ 1: ВАЛІДНА ПІДПИСАНА ТРАНЗАКЦІЯ ТА ПІДРОБКА СУМИ");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();

            Console.WriteLine("Створені гаманці:");
            Console.WriteLine($"  Alice   | Address: {aliceWallet.Address} | PublicKey: {Convert.ToHexString(aliceWallet.PublicKey)[..20]}...");
            Console.WriteLine($"  Bob     | Address: {bobWallet.Address} | PublicKey: {Convert.ToHexString(bobWallet.PublicKey)[..20]}...");
            Console.WriteLine($"  Charlie | Address: {charlieWallet.Address} | PublicKey: {Convert.ToHexString(charlieWallet.PublicKey)[..20]}...\n");

            // 1. Валідна транзакція Alice -> Bob (10)
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("1) Валідна транзакція: Alice -> Bob (Amount = 10), підпис alice.Sign(...)");
            Console.ResetColor();
            var validTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10m, aliceWallet);
            int countBefore = sigChain.Chain.Count;
            sigChain.AddBlock(new List<Transactions> { validTx });
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"   [OK] Блоків до: {countBefore} -> після: {sigChain.Chain.Count} (транзакцію прийнято!)\n");
            Console.ResetColor();

            // 2. Підробка суми після підписання
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("2) Підробка №1 (зміна суми): Alice підписує 50, зловмисник змінює Amount на 999999");
            Console.ResetColor();
            var tamperedAmountTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 50m, aliceWallet);
            Console.WriteLine($"   Підписана сума: {tamperedAmountTx.Amount}");
            tamperedAmountTx.Amount = 999999m;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"   Підмінена сума: {tamperedAmountTx.Amount}");
            Console.ResetColor();
            countBefore = sigChain.Chain.Count;
            sigChain.AddBlock(new List<Transactions> { tamperedAmountTx });
            Console.WriteLine($"   Блоків до: {countBefore} -> після: {sigChain.Chain.Count} (підробку відхилено!)\n");

            if (!Console.IsInputRedirected)
            {
                Console.Write("Натисніть Enter для переходу до Рівня 2 (підпис чужим гаманцем)...");
                Console.ReadLine();
                if (!Console.IsOutputRedirected) Console.Clear();
            }

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #5 — РІВЕНЬ 2: ПІДРОБКА ПІДПИСУ ЧУЖИМ ГАМАНЦЕМ (bob.Sign для Alice)");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();

            // 3. Рівень 2А: From = alice.Address, PublicKey = alice.PublicKey, але підпис bob.Sign(...)
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("3) Атака 2А: From = alice.Address, PublicKey = alice.PublicKey, підпис = bob.Sign(...)");
            Console.ResetColor();
            var forgedTxA = new Transactions(aliceWallet.Address, bobWallet.Address, 100m, aliceWallet.PublicKey);
            forgedTxA.Signature = bobWallet.Sign(forgedTxA.GetDataToSign());
            Console.WriteLine($"   Транзакція: From={forgedTxA.From} -> To={forgedTxA.To} | Amount={forgedTxA.Amount}");
            Console.WriteLine($"   Підписано гаманцем: Bob (Signature: {Convert.ToHexString(forgedTxA.Signature)[..24]}...)");
            countBefore = sigChain.Chain.Count;
            sigChain.AddBlock(new List<Transactions> { forgedTxA });
            Console.WriteLine($"   Блоків до: {countBefore} -> після: {sigChain.Chain.Count} (блокчейн відхилив чужий підпис!)\n");

            // 4. Рівень 2Б: From = alice.Address, PublicKey = bob.PublicKey, підпис = bob.Sign(...)
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("4) Атака 2Б (хитра): From = alice.Address, але Боб підставляє СВІЙ bob.PublicKey + bob.Sign(...)");
            Console.ResetColor();
            var forgedTxB = new Transactions(aliceWallet.Address, bobWallet.Address, 250m, bobWallet.PublicKey);
            forgedTxB.Signature = bobWallet.Sign(forgedTxB.GetDataToSign());
            Console.WriteLine($"   Транзакція: From={forgedTxB.From} (Alice) -> To={forgedTxB.To} (Bob) | Amount={forgedTxB.Amount}");
            Console.WriteLine($"   Підкладено PublicKey: Bob (адреса з ключа: {walletService.GetAddress(forgedTxB.PublicKey)})");
            Console.WriteLine($"   Підписано гаманцем:   Bob (Signature: {Convert.ToHexString(forgedTxB.Signature)[..24]}...)");
            countBefore = sigChain.Chain.Count;
            sigChain.AddBlock(new List<Transactions> { forgedTxB });
            Console.WriteLine($"   Блоків до: {countBefore} -> після: {sigChain.Chain.Count} (блокчейн помітив невідповідність From і PublicKey!)\n");

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("5) Фінальний аудит блокчейну (AuditBlockchain()):");
            Console.ResetColor();
            sigChain.AuditBlockchain();
            break;
        }
        case "24":
        {
            Console.WriteLine("=== Баланс гаманців ===");
            foreach (var wallet in wallets.Values)
            {
                decimal confirmed = blockChainService.GetBalance(wallet.Address);
                decimal available = blockChainService.GetBalance(wallet.Address, tempListTransactions);
                Console.WriteLine($"  {wallet.Name,-10} | Address: {wallet.Address} | Підтверджено: {confirmed:F2} | Доступно: {available:F2}");
            }

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для повернення в меню...");
                Console.ReadLine();
            }
            break;
        }
        case "25":
        {
            Console.Write("Введіть ім'я гаманця (напр. Alice / Bob / Charlie): ");
            string walletName = Console.ReadLine()?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(walletName))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[Помилка] Ім'я гаманця не може бути порожнім.");
                Console.ResetColor();
                break;
            }

            if (!wallets.TryGetValue(walletName, out var selectedWallet))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Помилка] Гаманець '{walletName}' не знайдено. Доступні: {string.Join(", ", wallets.Keys)}");
                Console.ResetColor();
                break;
            }

            displayService.PrintTransactionHistory(blockChainService, selectedWallet, tempListTransactions);

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для повернення в меню...");
                Console.ReadLine();
            }
            break;
        }
        case "26":
        {
            if (!Console.IsOutputRedirected) Console.Clear();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("===========================================================================");
            Console.WriteLine("  ДЗ #6 — ХАЛВІНГ ВИНАГОРОДИ МАЙНЕРА (HALVING КОЖНІ 5 БЛОКІВ)");
            Console.WriteLine("===========================================================================\n");
            Console.ResetColor();

            var halvingChain = new BlockChain(2);
            var minerWallet = walletService.CreateWallet("MinerAlice");

            Console.WriteLine($"Майнер:            {minerWallet.Name} ({minerWallet.Address})");
            Console.WriteLine($"Початкова нагорода: {halvingChain.GetCurrentReward()} монет");
            Console.WriteLine($"Інтервал halving:   кожні {halvingChain._halvingInterval} блоків\n");

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine(" Блок | Епоха | GetCurrentReward() | Coinbase у блоці | Баланс майнера");
            Console.WriteLine("------+-------+--------------------+------------------+----------------");
            Console.ResetColor();

            decimal previousReward = halvingChain.GetCurrentReward();
            int blocksToMine = 16;

            for (int i = 1; i <= blocksToMine; i++)
            {
                decimal expectedReward = halvingChain.GetCurrentReward();
                int epoch = (halvingChain.Chain.Count - 1) / halvingChain._halvingInterval;

                if (i > 1 && expectedReward < previousReward)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"  >>> [HALVING #{epoch}] Нагорода зменшилась вдвічі: {previousReward} -> {expectedReward}");
                    Console.ResetColor();
                }

                // Тимчасово перенаправляємо стандартний лог майнінгу, щоб таблиця була чистою та наочною
                var originalOut = Console.Out;
                using (var mutedOut = new StringWriter())
                {
                    Console.SetOut(mutedOut);
                    halvingChain.AddBlock(new List<Transactions>(), minerWallet.Address);
                    Console.SetOut(originalOut);
                }

                var minedBlock = halvingChain.Chain[^1];
                var coinbaseTx = minedBlock.Transactions.FirstOrDefault(t => t.isCoinbase);
                decimal actualReward = coinbaseTx?.Amount ?? 0m;
                decimal balance = halvingChain.GetBalance(minerWallet.Address);

                Console.WriteLine($" #{minedBlock.Index,-3} |   {epoch,-3} | {expectedReward,18:F2} | {actualReward,16:F2} | {balance,14:F2}");
                previousReward = expectedReward;
            }

            Console.WriteLine("------+-------+--------------------+------------------+----------------");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\nПідсумок після {blocksToMine} замайнених блоків (усього в ланцюгу з Genesis: {halvingChain.Chain.Count}):");
            Console.WriteLine($"  Блоки #1-#5   (Епоха 0): 5 x 10.00 = 50.00");
            Console.WriteLine($"  Блоки #6-#10  (Епоха 1): 5 x  5.00 = 25.00");
            Console.WriteLine($"  Блоки #11-#15 (Епоха 2): 5 x  2.50 = 12.50");
            Console.WriteLine($"  Блок  #16     (Епоха 3): 1 x  1.25 =  1.25");
            Console.WriteLine($"  Загальний баланс {minerWallet.Name}: {halvingChain.GetBalance(minerWallet.Address):F2}");
            Console.WriteLine($"  Наступна нагорода GetCurrentReward() для блоку #{halvingChain.Chain.Count}: {halvingChain.GetCurrentReward():F2}\n");
            Console.ResetColor();

            halvingChain.AuditBlockchain();

            if (!Console.IsInputRedirected)
            {
                Console.Write("\nНатисніть Enter для повернення в меню...");
                Console.ReadLine();
            }
            break;
        }
        case "27":
        {
            Console.WriteLine("=== Додати транзакцію до мемпулу ===");
            Console.Write("Відправник (наприклад Alice, Bob, Charlie; Enter = Alice): ");
            string fromName = Console.ReadLine()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(fromName)) fromName = "Alice";

            Console.Write("Отримувач (Enter = Bob): ");
            string toName = Console.ReadLine()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(toName)) toName = "Bob";

            Console.Write("Сума (Enter = 5): ");
            string amountRaw = Console.ReadLine()?.Trim() ?? "";
            decimal amount = decimal.TryParse(amountRaw, out decimal parsedAmt) ? parsedAmt : 5m;

            var fromWallet = GetOrCreateWallet(fromName);
            var toWallet = GetOrCreateWallet(toName);

            try
            {
                var tx = transactionService.CreateTransaction(fromWallet.Address, toWallet.Address, amount, fromWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                if (ok)
                {
                    SaveAllState();
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"[Mempool] Транзакцію #{tx.Id} ({fromName} -> {toName}, {amount}) додано! У мемпулі зараз: {blockChainService.Mempool.Count}");
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Mempool] Відхилено: {err}");
                    Console.ResetColor();
                }
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Помилка створення транзакції] {ex.Message}");
                Console.ResetColor();
            }
            break;
        }
        case "28":
        {
            displayService.DisplayMempool(blockChainService.Mempool.Pending.ToList());
            break;
        }
        case "29":
        {
            Console.Write("Хто майнить блок (Enter = Alice): ");
            string minerName = Console.ReadLine()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(minerName)) minerName = "Alice";

            var minerWallet = GetOrCreateWallet(minerName);
            Console.WriteLine($"[Mempool] Запуск MineBlock для майнера {minerWallet.Name} ({minerWallet.Address})...");
            blockChainService.MineBlock(minerWallet.Address);
            Console.WriteLine($"[Mempool] Залишилось транзакцій у мемпулі: {blockChainService.Mempool.Count}");
            Console.WriteLine($"[Баланс] {minerWallet.Name}: {blockChainService.GetBalance(minerWallet.Address):F2}");
            break;
        }
        case "22":
        {
            Console.WriteLine("1. Create wallet");
            Console.WriteLine("2. Select active wallet");
            Console.Write("Choice: ");
            var wChoice = Console.ReadLine()?.Trim();

            if (wChoice == "1")
            {
                Console.Write("Name: ");
                var newName = Console.ReadLine()?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(newName) && !wallets.ContainsKey(newName))
                {
                    var created = walletService.CreateWallet(newName);
                    wallets[newName] = created;
                    SaveAllState();
                    Console.WriteLine($"Created: {created.Name} ({created.Address})");
                }
                else
                {
                    Console.WriteLine("Invalid or duplicate name.");
                }
            }
            else if (wChoice == "2")
            {
                var list = wallets.Values.ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    string mark = string.Equals(list[i].Address, activeWallet.Address, StringComparison.OrdinalIgnoreCase) ? " *" : "";
                    Console.WriteLine($"{i + 1}. {list[i].Name}{mark}");
                }
                Console.Write("Number: ");
                if (int.TryParse(Console.ReadLine()?.Trim(), out int idx) && idx >= 1 && idx <= list.Count)
                {
                    activeWallet = list[idx - 1];
                    SaveAllState();
                    Console.WriteLine($"Active: {activeWallet.Name}");
                }
            }
            break;
        }
        case "23":
        {
            Console.WriteLine("1. Search transaction by ID (local)");
            Console.WriteLine("2. Request & verify Merkle Proof from peer (P2P)");
            Console.Write("Choice: ");
            var eChoice = Console.ReadLine()?.Trim();

            if (eChoice == "1")
            {
                Console.Write("TxId: ");
                if (!int.TryParse(Console.ReadLine()?.Trim(), out int txId))
                {
                    Console.WriteLine("Invalid TxId.");
                    break;
                }

                var (status, tx, block, confirmations) = blockChainService.SearchTransactionById(txId);
                if (status == "NotFound" || tx == null)
                {
                    Console.WriteLine($"Transaction #{txId}: Not Found.");
                }
                else if (status == "InMempool")
                {
                    Console.WriteLine($"Transaction #{tx.Id} | Status: Pending (Mempool) | Confirmations: 0");
                    Console.WriteLine($"  From: {tx.From} -> To: {tx.To} | Amount: {tx.Amount} | Fee: {tx.Fee}");
                }
                else if (block != null)
                {
                    Console.WriteLine($"Transaction #{tx.Id} | Status: Confirmed | Block: #{block.Index} | Confirmations: {confirmations}");
                    Console.WriteLine($"  From: {tx.From} -> To: {tx.To} | Amount: {tx.Amount} | Fee: {tx.Fee}");

                    var merkleService = new MerkleService();
                    int txIndex = block.Transactions.FindIndex(t => t.Id == tx.Id);
                    var proof = merkleService.BuildProof(block.Transactions, txIndex);
                    string txHash = merkleService.HashTransaction(tx);
                    bool valid = merkleService.VerifyProof(txHash, proof, block.MerkleRoot);
                    Console.WriteLine($"  Merkle Root: {block.MerkleRoot}");
                    Console.WriteLine($"  Proof steps ({proof.Count}):");
                    for (int i = 0; i < proof.Count; i++)
                    {
                        string side = proof[i].IsLeft ? "LEFT" : "RIGHT";
                        Console.WriteLine($"    [{i}] {side}: {proof[i].Hash}");
                    }
                    Console.WriteLine($"  Local Proof Valid: {valid}");
                }
            }
            else if (eChoice == "2")
            {
                if (p2pService == null)
                {
                    Console.WriteLine("P2P is not running.");
                    break;
                }

                Console.Write("TxId: ");
                if (!int.TryParse(Console.ReadLine()?.Trim(), out int txId))
                {
                    Console.WriteLine("Invalid TxId.");
                    break;
                }

                Console.Write("Peer IP (Enter = 127.0.0.1): ");
                var peerIp = Console.ReadLine()?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(peerIp)) peerIp = "127.0.0.1";

                Console.Write("Peer Port: ");
                if (!int.TryParse(Console.ReadLine()?.Trim(), out int peerPort) || peerPort <= 0)
                {
                    Console.WriteLine("Invalid port.");
                    break;
                }

                var proofResp = await p2pService.RequestMerkleProofAsync(txId, peerIp, peerPort);
                if (proofResp == null)
                {
                    Console.WriteLine("No response from peer.");
                    break;
                }

                if (proofResp.Status == "NotFound")
                {
                    Console.WriteLine($"Peer reported: Transaction #{txId} not found.");
                    break;
                }

                if (proofResp.Status == "InMempool")
                {
                    Console.WriteLine($"Peer reported: Transaction #{txId} is in Mempool (not yet in a block, no Merkle Proof).");
                    break;
                }

                if (proofResp.Transaction == null || proofResp.Proof == null || proofResp.BlockIndex == null)
                {
                    Console.WriteLine("Incomplete proof response.");
                    break;
                }

                var localBlock = blockChainService.Chain.FirstOrDefault(b => b.Index == proofResp.BlockIndex.Value);
                if (localBlock == null)
                {
                    Console.WriteLine($"Block #{proofResp.BlockIndex.Value} is missing in local blockchain. Cannot verify Merkle Proof.");
                    break;
                }

                if (!string.IsNullOrEmpty(proofResp.BlockHash) && localBlock.Hash != proofResp.BlockHash)
                {
                    Console.WriteLine($"Block #{proofResp.BlockIndex.Value} hash mismatch with local chain. Cannot trust Merkle Proof.");
                    break;
                }

                var merkleService = new MerkleService();
                string txHash = merkleService.HashTransaction(proofResp.Transaction);
                bool isValid = merkleService.VerifyProof(txHash, proofResp.Proof, localBlock.MerkleRoot);
                Console.WriteLine($"Received Merkle Proof for Tx #{proofResp.Transaction.Id} in Block #{proofResp.BlockIndex.Value} ({proofResp.Proof.Count} steps).");
                Console.WriteLine($"Independent Verification against local MerkleRoot: {(isValid ? "VALID" : "INVALID")}");
            }
            break;
        }
        case "0":
        {
            if (backgroundMiningTask != null && !backgroundMiningTask.IsCompleted)
            {
                Console.WriteLine("Очікуємо завершення фонового майнінгу перед виходом...");
                await backgroundMiningTask;
            }
            running = false;
            break;
        }
        default:
        {
            Console.WriteLine("Невірний вибір, спробуйте ще раз.");
            break;
        }
    }
}
#endif
