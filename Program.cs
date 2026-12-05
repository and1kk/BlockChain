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
var blockChainService = new BlockChain(4);

var wallets = new Dictionary<string, Wallet>(StringComparer.OrdinalIgnoreCase)
{
    ["Bob"] = bobWallet,
    ["Alice"] = aliceWallet,
    ["Charlie"] = charlieWallet
};

Wallet GetOrCreateWallet(string name)
{
    if (!wallets.TryGetValue(name, out var wallet))
    {
        wallet = walletService.CreateWallet(name);
        wallets[name] = wallet;
    }
    return wallet;
}

while (true)
{
    Console.WriteLine($"\n=== Меню Блокчейну (Mempool: {blockChainService.Mempool.Count} | Видалено прострочених: {blockChainService.Mempool.RemovedExpiredCount}) ===");
    Console.WriteLine("1. Mine Block (замайнити блок із мемпулу)");
    Console.WriteLine("2. Add Transaction (додати транзакцію в мемпул)");
    Console.WriteLine("3. Display Chain (показати ланцюжок)");
    Console.WriteLine("4. Display Mempool (показати мемпул, час очікування та видалені)");
    Console.WriteLine("5. Validate Chain (перевірити валідність)");
    Console.WriteLine("6. Display Wallet Balances (баланси гаманців)");
    Console.WriteLine("7. Додати 7 транзакцій у мемпул");
    Console.WriteLine("8. Справедливий вибір транзакцій (20 від Alice + по 1 від Bob і Charlie)");
    Console.WriteLine("9. Статистика майнінгу (створені монети з Coinbase-транзакцій)");
    Console.WriteLine("10. [ДЗ #7] Демо: Статистика майнінгу (2 блоки по 10 монет + переказ)");
    Console.WriteLine("11. [ДЗ #8] Демо: Термін життя транзакцій у Mempool (TTL = 60 с)");
    Console.WriteLine("0. Exit (вихід)");
    Console.Write("Select an option: ");

    var input = Console.ReadLine()?.Trim();
    Console.WriteLine();

    switch (input)
    {
        case "1":
            blockChainService.MineBlock(aliceWallet.Address);
            break;
        case "2":
        {
            Console.Write("Відправник (Enter = Alice): ");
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
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"[Mempool] Транзакцію #{tx.Id} ({fromName} -> {toName}, {amount}) додано! У мемпулі: {blockChainService.Mempool.Count}");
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
                Console.WriteLine($"[Помилка] {ex.Message}");
                Console.ResetColor();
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
            Console.WriteLine("Wallet Balances:");
            Console.WriteLine($"Bob:     {blockChainService.GetBalance(bobWallet.Address):F2}");
            Console.WriteLine($"Alice:   {blockChainService.GetBalance(aliceWallet.Address):F2}");
            Console.WriteLine($"Charlie: {blockChainService.GetBalance(charlieWallet.Address):F2}");
            break;
        case "7":
        {
            Console.WriteLine("=== Додаємо 7 транзакцій від Alice у мемпул (по 10 монет) ===");
            Wallet[] recipients = { bobWallet, charlieWallet };
            for (int i = 1; i <= 7; i++)
            {
                var toWallet = recipients[(i - 1) % recipients.Length];
                var tx = transactionService.CreateTransaction(aliceWallet.Address, toWallet.Address, 10m, aliceWallet);
                var (ok, err) = blockChainService.AddTransactionToMempool(tx);
                if (ok)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"  [{i}/7] OK: #{tx.Id} Alice -> {toWallet.Name} (10)");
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
                if (blockChainService.GetBalance(aliceWallet.Address) < 40m)
                    blockChainService.AddBlock(new List<Transactions>(), aliceWallet.Address);
                if (blockChainService.GetBalance(bobWallet.Address) < 5m)
                    blockChainService.AddBlock(new List<Transactions>(), bobWallet.Address);
                if (blockChainService.GetBalance(charlieWallet.Address) < 5m)
                    blockChainService.AddBlock(new List<Transactions>(), charlieWallet.Address);
                Console.SetOut(originalOut);
            }

            // Alice: 20 транзакцій по 2 монети (40), Bob: 1 (5), Charlie: 1 (5)
            int added = 0;
            for (int i = 1; i <= 20; i++)
            {
                var tx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 2m, aliceWallet);
                if (blockChainService.AddTransactionToMempool(tx).isValid) added++;
            }

            var bobTx = transactionService.CreateTransaction(bobWallet.Address, charlieWallet.Address, 5m, bobWallet);
            if (blockChainService.AddTransactionToMempool(bobTx).isValid) added++;

            var charlieTx = transactionService.CreateTransaction(charlieWallet.Address, aliceWallet.Address, 5m, charlieWallet);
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
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("======================================================================");
            Console.WriteLine("     ДЗ #7 — СТАТИСТИКА МАЙНІНГУ (ПІДРАХУНОК COINBASE-МОНЕТ)");
            Console.WriteLine("======================================================================");
            Console.ResetColor();

            var demoChain = new BlockChain(difficulty: 3, miningReward: 10m);
            var demoAlice = walletService.CreateWallet("Alice");
            var demoBob = walletService.CreateWallet("Bob");

            Console.WriteLine($"\nГаманці: Alice ({demoAlice.Address}), Bob ({demoBob.Address})");
            Console.WriteLine($"Винагорода за майнінг блоку: {demoChain.GetCurrentReward():F2} монет\n");

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("[Крок 1] Майнимо 2 блоки з винагородою по 10 монет для Alice...");
            Console.ResetColor();
            demoChain.MineBlock(demoAlice.Address);
            demoChain.MineBlock(demoAlice.Address);

            Console.WriteLine($"\nБаланси після майнінгу 2 блоків: Alice = {demoChain.GetBalance(demoAlice.Address):F2}, Bob = {demoChain.GetBalance(demoBob.Address):F2}\n");
            displayService.DisplayMiningStatistics(demoChain);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 2] Виконуємо звичайний переказ Alice -> Bob на 7.00 монет (без нової Coinbase-винагороди)...");
            Console.ResetColor();
            var transferTx = transactionService.CreateTransaction(demoAlice.Address, demoBob.Address, 7m, demoAlice);
            demoChain.AddBlock(new List<Transactions> { transferTx }, minerAddress: null, checkBalance: true);

            Console.WriteLine($"\nБаланси після переказу: Alice = {demoChain.GetBalance(demoAlice.Address):F2}, Bob = {demoChain.GetBalance(demoBob.Address):F2}");
            Console.WriteLine($"Перевірка: загальна сума на гаманцях = {demoChain.GetBalance(demoAlice.Address) + demoChain.GetBalance(demoBob.Address):F2} монет\n");

            displayService.DisplayMiningStatistics(demoChain);

            var stats = demoChain.GetMiningStatistics();
            Console.ForegroundColor = stats.TotalCoinsCreated == 20m ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine($"\n[Перевірка] Створено монет після звичайного переказу: {stats.TotalCoinsCreated:F2} (очікувано: 20.00 — НЕ змінилось!)");
            Console.ResetColor();

            Console.WriteLine();
            demoChain.AuditBlockchain();
            Console.Write("\nНатисніть Enter для повернення в меню...");
            Console.ReadLine();
            break;
        }
        case "11":
        {
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("======================================================================");
            Console.WriteLine("   ДЗ #8 — ТЕРМІН ЖИТТЯ ТРАНЗАКЦІЙ У MEMPOOL (TTL = 60 СЕКУНД)");
            Console.WriteLine("======================================================================");
            Console.ResetColor();

            var ttlChain = new BlockChain(difficulty: 3, miningReward: 100m, mempoolTtl: TimeSpan.FromSeconds(60));
            var demoAlice = walletService.CreateWallet("Alice");
            var demoBob = walletService.CreateWallet("Bob");
            var demoCharlie = walletService.CreateWallet("Charlie");
            var demoMiner = walletService.CreateWallet("Miner");

            Console.WriteLine($"\nГаманці: Alice ({demoAlice.Address}), Bob ({demoBob.Address}), Charlie ({demoCharlie.Address}), Miner ({demoMiner.Address})");
            Console.WriteLine($"Термін життя транзакції у Mempool (TTL): {ttlChain.Mempool.TransactionTtl.TotalSeconds:0} секунд\n");

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("[Крок 1] Майнимо початковий блок для Alice (+100 монет)...");
            Console.ResetColor();
            ttlChain.MineBlock(demoAlice.Address);
            Console.WriteLine($"Доступний баланс Alice: {ttlChain.GetBalance(demoAlice.Address):F2} монет\n");

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("[Крок 2] Alice створює транзакцію #1: Alice -> Bob на 80.00 монет (додаємо у Mempool, НЕ майнимо)...");
            Console.ResetColor();
            var tx1 = transactionService.CreateTransaction(demoAlice.Address, demoBob.Address, 80m, demoAlice);
            var (ok1, err1) = ttlChain.AddTransactionToMempool(tx1);
            if (ok1)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"  [OK] Транзакцію #{tx1.Id} (Alice -> Bob, 80.00) додано до Mempool.");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"  [Помилка] {err1}");
                Console.ResetColor();
            }
            Console.WriteLine($"  Доступний баланс Alice (з урахуванням резерву 80.00): {ttlChain.GetBalance(demoAlice.Address):F2} монет");
            displayService.DisplayMempool(ttlChain.Mempool);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 3] Alice намагається зробити новий переказ Alice -> Charlie на 50.00 монет (поки 80.00 зарезервовано)...");
            Console.ResetColor();
            var tx2 = transactionService.CreateTransaction(demoAlice.Address, demoCharlie.Address, 50m, demoAlice);
            var (ok2, err2) = ttlChain.AddTransactionToMempool(tx2);
            if (!ok2)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"  [ВІДХИЛЕНО] Переказ неможливий через зарезервовані кошти: {err2}");
                Console.ResetColor();
            }

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 4] Очікуємо 30 секунд (перевіряємо час очікування транзакції у Mempool)...");
            Console.ResetColor();
            Thread.Sleep(TimeSpan.FromSeconds(30));
            displayService.DisplayMempool(ttlChain.Mempool);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 5] Очікуємо ще 31 секунду (загалом > 60 с — завершення терміну життя транзакції)...");
            Console.ResetColor();
            Thread.Sleep(TimeSpan.FromSeconds(31));
            displayService.DisplayMempool(ttlChain.Mempool);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 6] Alice повторно надсилає переказ Alice -> Charlie на 50.00 монет...");
            Console.ResetColor();
            var tx3 = transactionService.CreateTransaction(demoAlice.Address, demoCharlie.Address, 50m, demoAlice);
            var (ok3, err3) = ttlChain.AddTransactionToMempool(tx3);
            if (ok3)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"  [OK] Транзакцію #{tx3.Id} (Alice -> Charlie, 50.00) ПРИЙНЯТО до Mempool!");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"  [Помилка] {err3}");
                Console.ResetColor();
            }
            Console.WriteLine($"  Доступний баланс Alice після резерву 50.00: {ttlChain.GetBalance(demoAlice.Address):F2} монет");
            displayService.DisplayMempool(ttlChain.Mempool);

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[Крок 7] Miner майнить блок (перед майнінгом також очищається Mempool)...");
            Console.ResetColor();
            ttlChain.MineBlock(demoMiner.Address);

            Console.WriteLine("\nПідсумкові баланси після майнінгу:");
            Console.WriteLine($"  Alice:   {ttlChain.GetBalance(demoAlice.Address):F2} монет (було 100, надіслала 50 до Charlie)");
            Console.WriteLine($"  Bob:     {ttlChain.GetBalance(demoBob.Address):F2} монет (прострочена транзакція на 80 видалена)");
            Console.WriteLine($"  Charlie: {ttlChain.GetBalance(demoCharlie.Address):F2} монет (отримав 50 від Alice)");
            Console.WriteLine($"  Miner:   {ttlChain.GetBalance(demoMiner.Address):F2} монет (винагорода за майнінг)");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\nУсього видалено прострочених транзакцій за сесію: {ttlChain.Mempool.RemovedExpiredCount}");
            Console.WriteLine($"Валідність блокчейну: {(ttlChain.IsChainValid() ? "ВАЛІДНИЙ" : "НЕВАЛІДНИЙ")}");
            Console.ResetColor();
            Console.Write("\nНатисніть Enter для повернення в меню...");
            Console.ReadLine();
            break;
        }
        case "0":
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
