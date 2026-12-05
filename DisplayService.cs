using WalletApp;

namespace BlockChainP33;

public class DisplayService
{
    public void DisplayBlockDetails(Block block)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"--- Блок #{block.Index} ---");
        Console.ResetColor();
        Console.WriteLine($"Index:        {block.Index}");
        Console.WriteLine($"Timestamp:    {block.Timestamp:yyyy-MM-dd HH:mm:ss}");
        Console.WriteLine($"PreviousHash: {block.PreviousHash}");
        Console.WriteLine($"Hash:         {block.Hash}");
        Console.WriteLine($"Nonce: {block.Nonce} | Difficulty: {block.DifficultyAtMining} | Duration: {block.MiningDuration:F4} с | Attempts: {block.Attempts}");
        if (block.Transactions.Count == 0)
        {
            Console.WriteLine("Transactions: [Genesis / Немає транзакцій]");
        }
        else
        {
            Console.WriteLine($"Transactions ({block.Transactions.Count}):");
            foreach (var tx in block.Transactions)
            {
                Console.WriteLine($"  -> [ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
            }
        }
        Console.WriteLine(new string('-', 75));
    }

    public void DisplayChain(BlockChain blockChain)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"=== ВЕСЬ ЛАНЦЮГ BLOCKCHAIN (Блоків: {blockChain.Chain.Count}) ===");
        Console.ResetColor();
        foreach (var block in blockChain.Chain)
        {
            DisplayBlockDetails(block);
        }
    }

    public void DisplayMempool(Models.Mempool mempool)
    {
        var pendingWithWait = mempool.GetPendingWithWaitingTime();

        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"=== Mempool (очікує: {pendingWithWait.Count} | TTL: {mempool.TransactionTtl.TotalSeconds:0} с | видалено прострочених: {mempool.RemovedExpiredCount}) ===");
        Console.ResetColor();

        if (pendingWithWait.Count == 0)
        {
            Console.WriteLine("  (Mempool порожній)");
            return;
        }

        foreach (var (tx, waiting, remaining) in pendingWithWait)
        {
            bool isExpired = waiting > mempool.TransactionTtl;
            Console.ForegroundColor = isExpired ? ConsoleColor.Red : ConsoleColor.White;
            string status = isExpired
                ? "ПРОСТРОЧЕНА (буде видалена при очищенні)"
                : $"залишилось {remaining.TotalSeconds:F1} с";
            Console.WriteLine($"  [ID: {tx.Id}] {tx.From} -> {tx.To} | Сума: {tx.Amount:F2} | Очікування: {waiting.TotalSeconds:F1} с ({status})");
            Console.ResetColor();
        }
    }

    public void DisplayMempool(List<Models.Transactions> mempool)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"Pending Transactions in Mempool ({mempool.Count}):");
        Console.ResetColor();
        if (mempool.Count == 0)
        {
            Console.WriteLine("  (Mempool is empty)");
            return;
        }
        foreach (var transaction in mempool)
        {
            Console.WriteLine($"  [ID: {transaction.Id}] Transaction: From {transaction.From} To {transaction.To} Amount {transaction.Amount}");
        }
    }

    public void DisplayMiningStatistics(BlockChain blockChain)
    {
        var stats = blockChain.GetMiningStatistics();

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("======================================================================");
        Console.WriteLine("                        СТАТИСТИКА МАЙНІНГУ");
        Console.WriteLine("======================================================================");
        Console.ResetColor();

        Console.WriteLine($"  Усього блоків у блокчейні:          {stats.TotalBlocks}");
        Console.WriteLine($"  Coinbase-транзакцій (винагород):    {stats.CoinbaseTransactionsCount}");
        Console.WriteLine($"  Звичайних переказів між гаманцями:  {stats.RegularTransactionsCount} (обсяг: {stats.TotalRegularTransfersAmount:F2} монет)");

        if (stats.BlockRewards.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("  Coinbase-транзакції по блоках:");
            foreach (var (blockIndex, minerAddress, reward) in stats.BlockRewards)
            {
                Console.WriteLine($"    Блок #{blockIndex,-3} | Майнер: {minerAddress,-12} | Винагорода: +{reward:F2} монет");
            }
        }

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"  >>> Усього створено монет у всьому блокчейні: {stats.TotalCoinsCreated:F2} монет <<<");
        Console.ResetColor();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("======================================================================");
        Console.ResetColor();
    }

    public void SearchBlockByIndex(BlockChain blockChain, int index)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"=== Blockchain Explorer: Пошук блоку за Index = {index} ===");
        Console.ResetColor();

        var block = blockChain.FindBlockByIndex(index);
        if (block != null)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"[Знайдено блок #{block.Index}] Усі властивості блоку:");
            Console.ResetColor();
            DisplayBlockDetails(block);
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Блок із Index = {index} не знайдено.");
            Console.ResetColor();
        }
    }

    public void SearchBlocksByTransactionText(BlockChain blockChain, string searchText)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"=== Blockchain Explorer: Пошук блоків за текстом у транзакціях: \"{searchText}\" ===");
        Console.ResetColor();

        var blocks = blockChain.SearchBlocksByTransactionText(searchText);
        if (blocks.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Блоків із текстом \"{searchText}\" у транзакціях не знайдено.");
            Console.ResetColor();
            return;
        }

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"Знайдено блоків: {blocks.Count}");
        Console.ResetColor();
        foreach (var block in blocks)
        {
            DisplayBlockDetails(block);
        }
    }

    public void DisplayTransactions(BlockChain blockChain, List<Models.Transactions> pendingTransactions)
    {
        Console.WriteLine("=== Очікуючі транзакції (ще не в блоці) ===");
        if (pendingTransactions.Count == 0)
        {
            Console.WriteLine("  Немає очікуючих транзакцій.");
        }
        else
        {
            for (int i = 0; i < pendingTransactions.Count; i++)
            {
                var tx = pendingTransactions[i];
                Console.WriteLine($"  [ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
            }
        }

        Console.WriteLine("\n=== Підтверджені транзакції (у блоках) ===");
        bool hasConfirmed = false;
        foreach (var block in blockChain.Chain)
        {
            foreach (var tx in block.Transactions)
            {
                hasConfirmed = true;
                Console.WriteLine($"  [Блок #{block.Index} | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
            }
        }

        if (!hasConfirmed)
        {
            Console.WriteLine("  У блоках ще немає транзакцій.");
        }
        Console.WriteLine(new string('-', 50));
    }

    public void SearchTransactionById(BlockChain blockChain, List<Models.Transactions> pendingTransactions, int txId)
    {
        var confirmedTx = blockChain.FindTransactionById(txId);
        if (confirmedTx != null)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"[Знайдено у блокчейні] ID: {confirmedTx.Id} | Від кого: {confirmedTx.From} | Скільки: {confirmedTx.Amount} | Кому: {confirmedTx.To} | Час: {confirmedTx.TimeStamp:HH:mm:ss}");
            Console.ResetColor();
            return;
        }

        var pendingTx = pendingTransactions.FirstOrDefault(tx => tx.Id == txId);
        if (pendingTx != null)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"[Знайдено в очікуючих] ID: {pendingTx.Id} | Від кого: {pendingTx.From} | Скільки: {pendingTx.Amount} | Кому: {pendingTx.To} | Час: {pendingTx.TimeStamp:HH:mm:ss}");
            Console.ResetColor();
            return;
        }

        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"Транзакцію з ID {txId} не знайдено.");
        Console.ResetColor();
    }

    public void SearchTransactionsByName(BlockChain blockChain, List<Models.Transactions> pendingTransactions, string name)
    {
        var blocks = blockChain.SearchTransactionsByName(name);
        var pending = pendingTransactions
            .Where(tx => tx.From.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                         tx.To.Equals(name, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Console.WriteLine($"=== Результати пошуку для '{name}' (всі транзакції) ===");
        bool found = false;

        foreach (var block in blocks)
        {
            foreach (var tx in block.Transactions.Where(tx =>
                tx.From.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                tx.To.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                found = true;
                Console.WriteLine($"  [Блок #{block.Index} | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
            }
        }

        foreach (var tx in pending)
        {
            found = true;
            Console.WriteLine($"  [Очікує | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
        }

        if (!found)
        {
            Console.WriteLine($"  Транзакцій користувача '{name}' не знайдено.");
        }
        Console.WriteLine(new string('-', 50));
    }

    public void SearchTransactionsBySender(BlockChain blockChain, List<Models.Transactions> pendingTransactions, string name)
    {
        var blocks = blockChain.SearchTransactionsBySender(name);
        var pending = pendingTransactions
            .Where(tx => tx.From.Equals(name, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Console.WriteLine($"=== Транзакції, де '{name}' є відправником ===");
        bool found = false;

        foreach (var block in blocks)
        {
            foreach (var tx in block.Transactions.Where(tx => tx.From.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                found = true;
                Console.WriteLine($"  [Блок #{block.Index} | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
            }
        }

        foreach (var tx in pending)
        {
            found = true;
            Console.WriteLine($"  [Очікує | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
        }

        if (!found)
        {
            Console.WriteLine($"  Транзакцій від '{name}' не знайдено.");
        }
        Console.WriteLine(new string('-', 50));
    }

    public void SearchTransactionsByRecipient(BlockChain blockChain, List<Models.Transactions> pendingTransactions, string name)
    {
        var blocks = blockChain.SearchTransactionsByReceiver(name);
        var pending = pendingTransactions
            .Where(tx => tx.To.Equals(name, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Console.WriteLine($"=== Транзакції, де '{name}' є отримувачем ===");
        bool found = false;

        foreach (var block in blocks)
        {
            foreach (var tx in block.Transactions.Where(tx => tx.To.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                found = true;
                Console.WriteLine($"  [Блок #{block.Index} | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
            }
        }

        foreach (var tx in pending)
        {
            found = true;
            Console.WriteLine($"  [Очікує | ID: {tx.Id}] Від кого: {tx.From} | Скільки: {tx.Amount} | Кому: {tx.To} | Час: {tx.TimeStamp:HH:mm:ss}");
        }

        if (!found)
        {
            Console.WriteLine($"  Транзакцій для '{name}' не знайдено.");
        }
        Console.WriteLine(new string('-', 50));
    }

    public void PrintTransactionHistory(BlockChain blockchain, Wallet wallet, List<Models.Transactions>? pendingTransactions = null)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"=== Історія транзакцій гаманця {wallet.Name} ({wallet.Address}) ===");
        Console.ResetColor();

        Console.WriteLine("\n--- Підтверджені (у блокчейні) ---");
        bool anyConfirmed = false;
        foreach (var block in blockchain.Chain)
        {
            foreach (var tx in block.Transactions)
            {
                bool isSender = tx.From.Equals(wallet.Address, StringComparison.OrdinalIgnoreCase);
                bool isReceiver = tx.To.Equals(wallet.Address, StringComparison.OrdinalIgnoreCase);
                if (!isSender && !isReceiver) continue;

                anyConfirmed = true;
                string type = tx.isCoinbase
                    ? "[Coinbase +]"
                    : (isReceiver && !isSender ? "[Вхідна +]" : "[Вихідна -]");

                Console.ForegroundColor = isReceiver && !isSender ? ConsoleColor.Green : ConsoleColor.Red;
                Console.WriteLine($"  Блок #{block.Index} | ID #{tx.Id} | {type} {tx.Amount:F2} | {tx.From} -> {tx.To} | {tx.TimeStamp:HH:mm:ss}");
                Console.ResetColor();
            }
        }
        if (!anyConfirmed)
        {
            Console.WriteLine("  Немає підтверджених транзакцій.");
        }

        if (pendingTransactions != null)
        {
            Console.WriteLine("\n--- В очікуванні (ще не замайнені) ---");
            bool anyPending = false;
            foreach (var tx in pendingTransactions)
            {
                bool isSender = tx.From.Equals(wallet.Address, StringComparison.OrdinalIgnoreCase);
                bool isReceiver = tx.To.Equals(wallet.Address, StringComparison.OrdinalIgnoreCase);
                if (!isSender && !isReceiver) continue;

                anyPending = true;
                string type = isReceiver && !isSender ? "[Очікує +]" : "[Очікує -]";

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"  ID #{tx.Id} | {type} {tx.Amount:F2} | {tx.From} -> {tx.To} | {tx.TimeStamp:HH:mm:ss}");
                Console.ResetColor();
            }
            if (!anyPending)
            {
                Console.WriteLine("  Немає транзакцій в очікуванні.");
            }
        }

        decimal confirmed = blockchain.GetBalance(wallet.Address);
        decimal available = blockchain.GetBalance(wallet.Address, pendingTransactions);
        Console.WriteLine($"\nПідтверджений баланс: {confirmed:F2} | Доступний баланс: {available:F2}");
        Console.WriteLine(new string('-', 65));
    }
}


