using Models;
using Service;
using WalletApp;

namespace BlockChainP33;

public class BlockChain
{
    public List<Block> Chain { get; set; }
    public readonly decimal _targetBlockDuration = 2; // Цільова тривалість майнінгу в секундах
    public readonly int _adjustmentInterval = 3; // Кількість блоків для корекції складності
    private readonly HashingService _hashingService;
    private readonly MiningService _miningService;
    private readonly WalletService _walletService;
    private readonly TransactionService _transactionService;
    private readonly int _maxTransactionsPerBlock = 5; // Максимальна кількість транзакцій в одному блоці
    private readonly BalanceService _balanceService;
    private readonly MerkleService _merkleService;
    public Mempool Mempool { get; }
    // public string TargetPrefix { get; set; } = "and";
    private readonly decimal _miningReward = 100; // Початкова нагорода за майнінг блоку
    public readonly int _halvingInterval = 5; // Кількість блоків для зменшення нагороди вдвічі (halving)
    public int Difficulty { get; set; } = 3;

    public record MiningStatistics(
        int TotalBlocks,
        int CoinbaseTransactionsCount,
        int RegularTransactionsCount,
        decimal TotalCoinsCreated,
        decimal TotalRegularTransfersAmount,
        List<(int BlockIndex, string MinerAddress, decimal Reward)> BlockRewards);

    public MiningStatistics GetMiningStatistics()
    {
        int coinbaseCount = 0;
        int regularCount = 0;
        decimal totalCoinsCreated = 0m;
        decimal totalRegularAmount = 0m;
        var blockRewards = new List<(int BlockIndex, string MinerAddress, decimal Reward)>();

        foreach (var block in Chain)
        {
            foreach (var tx in block.Transactions)
            {
                if (tx.isCoinbase)
                {
                    coinbaseCount++;
                    totalCoinsCreated += tx.Amount;
                    blockRewards.Add((block.Index, tx.To, tx.Amount));
                }
                else
                {
                    regularCount++;
                    totalRegularAmount += tx.Amount;
                }
            }
        }

        return new MiningStatistics(
            Chain.Count,
            coinbaseCount,
            regularCount,
            totalCoinsCreated,
            totalRegularAmount,
            blockRewards);
    }

    public record EconomyAuditReport(
        List<(string Name, string Address, decimal Balance)> WalletBalances,
        decimal TotalWalletBalances,
        decimal TotalFeesPaid,
        decimal TotalMinedCoinsWithoutFees,
        bool IsBalanced);

    public EconomyAuditReport GetEconomyAudit(IEnumerable<Wallet>? knownWallets = null)
    {
        var allTransactions = GetAllTransactions();
        var walletNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (knownWallets != null)
        {
            foreach (var wallet in knownWallets)
            {
                if (!string.IsNullOrWhiteSpace(wallet.Address))
                {
                    addresses.Add(wallet.Address);
                    walletNames[wallet.Address] = wallet.Name;
                }
            }
        }

        decimal totalCoinbase = 0m;
        decimal totalFeesPaid = 0m;

        foreach (var tx in allTransactions)
        {
            if (tx.isCoinbase)
            {
                totalCoinbase += tx.Amount;
                if (!string.IsNullOrWhiteSpace(tx.To))
                {
                    addresses.Add(tx.To);
                }
            }
            else
            {
                totalFeesPaid += tx.Fee;
                if (!string.IsNullOrWhiteSpace(tx.From))
                {
                    addresses.Add(tx.From);
                }
                if (!string.IsNullOrWhiteSpace(tx.To))
                {
                    addresses.Add(tx.To);
                }
            }
        }

        var walletBalances = new List<(string Name, string Address, decimal Balance)>();
        decimal totalWalletBalances = 0m;

        foreach (var address in addresses)
        {
            decimal balance = _balanceService.GetBalance(address, allTransactions);
            string name = walletNames.TryGetValue(address, out var knownName) ? knownName : "Unknown";
            walletBalances.Add((name, address, balance));
            totalWalletBalances += balance;
        }

        decimal totalMinedWithoutFees = totalCoinbase - totalFeesPaid;
        bool isBalanced = totalWalletBalances == totalMinedWithoutFees;

        return new EconomyAuditReport(
            walletBalances,
            totalWalletBalances,
            totalFeesPaid,
            totalMinedWithoutFees,
            isBalanced);
    }

    public decimal GetCurrentReward()
    {
        int minedBlocks = Math.Max(0, Chain.Count - 1);
        int halvings = minedBlocks / _halvingInterval;
        decimal reward = _miningReward;

        for (int i = 0; i < halvings; i++)
        {
            reward /= 2m;
            if (reward == 0m)
            {
                break;
            }
        }

        return reward;
    }
    private void AdjustDifficulty()
    {
        if (Chain.Count % _adjustmentInterval == 0 && Chain.Count > 0)
        {
            var lastBlock = Chain[Chain.Count - 1];
            var firstBlockInInterval = Chain[Chain.Count - _adjustmentInterval];

            var actualDuration = (decimal)(lastBlock.TimeStamp - firstBlockInInterval.TimeStamp).TotalSeconds;
            var expectedDuration = _targetBlockDuration * _adjustmentInterval;

            if (actualDuration < expectedDuration / 2 && Difficulty < 7)
            {
                Difficulty++;
                Console.WriteLine($"[Difficulty Adjustment] Збільшено складність до {Difficulty}");
            }
            else if (actualDuration > expectedDuration * 2 && Difficulty > 1)
            {
                Difficulty--;
                Console.WriteLine($"[Difficulty Adjustment] Зменшено складність до {Difficulty}");
            }
        }
    }
    // public BlockChain(string targetPrefix = "and")
    public BlockChain(int difficulty = 3, int maxTransactionsPerBlock = 5, string? genesisMinerAddress = null, decimal miningReward = 100m, TimeSpan? mempoolTtl = null)
    {
        Chain = new List<Block>();
        // TargetPrefix = targetPrefix;
        Difficulty = difficulty;
        _maxTransactionsPerBlock = maxTransactionsPerBlock;
        _miningReward = miningReward;
        _hashingService = new HashingService();
        _merkleService = new MerkleService(_hashingService);
        _miningService = new MiningService();
        _transactionService = new TransactionService();
        _walletService = new WalletService();
        _balanceService = new BalanceService();
        Mempool = new Mempool(_transactionService, mempoolTtl);
        AddGenesisBlock(genesisMinerAddress);
    }

    private void AddGenesisBlock(string? minerAddress = null)
    {
        var genesisTransactions = new List<Transactions>();
        if (!string.IsNullOrWhiteSpace(minerAddress))
        {
            genesisTransactions.Add(Transactions.CreateCoinbaseTransaction(minerAddress, _miningReward));
        }

        var genesisBlock = new Block
        {
            Index = 0,
            Transactions = genesisTransactions,
            MerkleRoot = _merkleService.ComputeMerkleRoot(genesisTransactions),
            PrevHash = "0",
            TimeStamp = new DateTime(2023, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            Nonce = 0,
            DifficultyAtMining = Difficulty
        };
        genesisBlock.Hash = _hashingService.ComputeBlockHash(genesisBlock);
        // _miningService.MineBlock(genesisBlock, TargetPrefix);
        _miningService.MineBlock(genesisBlock, Difficulty);
        Chain.Add(genesisBlock);
    }

    public Block? FindBlockByIndex(int index)
    {
        return Chain.FirstOrDefault(b => b.Index == index);
    }

    public List<Block> SearchBlocksByTransactionText(string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
            return new List<Block>();

        return Chain
            .Where(b => b.Transactions.Any(tx =>
                tx.From.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                tx.To.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                tx.Amount.ToString().Contains(searchText, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public List<Transactions> GetAllTransactions()
    {
        return Chain.SelectMany(b => b.Transactions).ToList();
    }

    public List<Transactions> CleanupExpiredMempoolTransactions(bool printLog = true)
    {
        var expired = Mempool.RemoveExpiredTransactions();
        if (expired.Count > 0 && printLog)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"[Mempool TTL] Очищено прострочених транзакцій (> {Mempool.TransactionTtl.TotalSeconds:0} с): {expired.Count} (усього видалено: {Mempool.RemovedExpiredCount})");
            foreach (var tx in expired)
            {
                Console.WriteLine($"  - Видалено #{tx.Id}: {tx.From} -> {tx.To} ({tx.Amount:F2} монет) — зарезервовані кошти знову доступні відправнику.");
            }
            Console.ResetColor();
        }
        return expired;
    }

    public decimal GetBalance(string address, List<Transactions>? pendingTransactions = null)
    {
        if (pendingTransactions == null)
        {
            Mempool.RemoveExpiredTransactions();
        }

        var pending = pendingTransactions ?? Mempool.Pending.ToList();
        return _balanceService.GetBalance(address, GetAllTransactions(), pending);
    }

    public (bool isValid, string errorMessage) AddTransactionToMempool(Transactions transaction)
    {
        CleanupExpiredMempoolTransactions();

        if (FindTransactionById(transaction.Id) != null)
        {
            return (false, $"Транзакція з ID #{transaction.Id} вже існує у блокчейні.");
        }

        if (Mempool.Pending.Any(t => t.Id == transaction.Id))
        {
            return (false, $"Транзакція з ID #{transaction.Id} вже знаходиться у мемпулі.");
        }

        var balanceCheck = _transactionService.ValidateBalance(
            transaction,
            GetAllTransactions(),
            Mempool.Pending.ToList());

        if (!balanceCheck.isValid)
        {
            return (false, balanceCheck.errorMessage);
        }

        return Mempool.AddTransaction(transaction);
    }

    public Block MineBlock(string minerAddress)
    {
        CleanupExpiredMempoolTransactions();

        var pendingTransactions = Mempool.PeekTransactions(_maxTransactionsPerBlock);
        if (pendingTransactions.Count == 0)
        {
            Console.WriteLine("Mempool is empty. Mining block with coinbase reward only...");
        }

        var totalFee = pendingTransactions.Sum(tx => tx.Fee);
        // Create a coinbase transaction for the miner
        var coinbaseTransaction = Transactions.CreateCoinbaseTransaction(minerAddress, GetCurrentReward() + totalFee);
        pendingTransactions.Insert(0, coinbaseTransaction);
        var newBlock = AddBlock(pendingTransactions, checkBalance: true);
        Mempool.RemoveTransactions(pendingTransactions);
        return newBlock;
    }

    private bool ValidateBlockTransactions(List<Transactions> transactions, List<Block> chain, bool checkBalance = true)
    {
        if (transactions == null || transactions.Count == 0 || transactions.Count > _maxTransactionsPerBlock + 1 || transactions.Any(t => t == null))
        {
            return false;
        }

        var coinbaseTransactions = transactions.Where(t => t.isCoinbase).ToList();
        if (coinbaseTransactions.Count != 1 || !transactions[0].isCoinbase)
        {
            return false;
        }

        var coinbaseValidation = _transactionService.ValidateTransaction(transactions[0]);
        if (!coinbaseValidation.isValid)
        {
            return false;
        }

        var acceptedTransactions = new List<Transactions>();
        var idsInNewBlock = new HashSet<int> { transactions[0].Id };

        foreach (var transaction in transactions.Skip(1))
        {
            if (transaction.isCoinbase)
            {
                return false;
            }

            if (!idsInNewBlock.Add(transaction.Id) || chain.Any(b => b.Transactions.Any(t => t.Id == transaction.Id)))
            {
                return false;
            }

            var validationResult = checkBalance
                ? _transactionService.ValidateTransactionBalance(transaction, chain, acceptedTransactions)
                : _transactionService.ValidateTransaction(transaction);

            if (!validationResult.isValid)
            {
                return false;
            }

            acceptedTransactions.Add(transaction);
        }

        return true;
    }

    public Block AddBlock(List<Transactions>? transactions = null, string? minerAddress = null, bool? checkBalance = null)
    {
        if (transactions == null)
        {
            CleanupExpiredMempoolTransactions();
            transactions = Mempool.PeekTransactionsFair(_maxTransactionsPerBlock);
        }

        bool shouldCheckBalance = checkBalance ?? !string.IsNullOrWhiteSpace(minerAddress);

        // Створюємо копію, щоб не змінювати список, переданий у метод
        var transactionsCopy = new List<Transactions>(transactions);
        if (!string.IsNullOrWhiteSpace(minerAddress))
        {
            decimal currentReward = GetCurrentReward();
            decimal totalFee = transactionsCopy.Sum(tx => tx.Fee);
            transactionsCopy.Insert(0, Transactions.CreateCoinbaseTransaction(minerAddress, currentReward + totalFee));
        }

        if (!ValidateBlockTransactions(transactionsCopy, Chain, shouldCheckBalance))
        {
            throw new InvalidOperationException("Invalid transactions in the block.");
        }

        var lastBlock = Chain[Chain.Count - 1];
        var newBlock = new Block
        {
            Index = lastBlock.Index + 1,
            Transactions = transactionsCopy,
            MerkleRoot = _merkleService.ComputeMerkleRoot(transactionsCopy),
            PrevHash = lastBlock.Hash,
            TimeStamp = DateTime.UtcNow,
            Nonce = 0,
            DifficultyAtMining = Difficulty
        };
        newBlock.Hash = _hashingService.ComputeBlockHash(newBlock);
        // _miningService.MineBlock(newBlock, TargetPrefix);
        _miningService.MineBlock(newBlock, Difficulty);
        Chain.Add(newBlock);
        Mempool.RemoveTransactions(transactions);
        AdjustDifficulty();
        return newBlock;
    }

    public bool TryAddBlock(Block block)
    {
        if (!ValidateBlock(block, Chain))
        {
            return false;
        }

        Chain.Add(block);
        Mempool.RemoveTransactions(block.Transactions);
        RevalidateMempool();
        AdjustDifficulty();
        return true;
    }

    private void RevalidateMempool()
    {
        var rejectedTransactions = new List<Transactions>();
        var acceptedPending = new List<Transactions>();

        foreach (var transaction in Mempool.Pending)
        {
            bool alreadyInChain = Chain.Any(b => b.Transactions.Any(t => t.Id == transaction.Id));
            if (alreadyInChain)
            {
                rejectedTransactions.Add(transaction);
                continue;
            }

            var validationResult = _transactionService.ValidateTransactionBalance(transaction, Chain, acceptedPending);
            if (!validationResult.isValid)
            {
                rejectedTransactions.Add(transaction);
            }
            else
            {
                acceptedPending.Add(transaction);
            }
        }

        Mempool.RemoveTransactions(rejectedTransactions);
    }

    private bool ValidateBlock(Block block, List<Block> chain)
    {
        if (block == null || block.Transactions == null || block.Transactions.Count == 0 || chain == null || chain.Count == 0)
        {
            return false;
        }

        if (!ValidateBlockTransactions(block.Transactions, chain, checkBalance: true))
        {
            return false;
        }

        var lastBlock = chain.Last();
        if (block.PrevHash != lastBlock.Hash)
        {
            return false;
        }

        if (block.Hash != _hashingService.ComputeBlockHash(block))
        {
            return false;
        }

        int blockDifficulty = block.DifficultyAtMining > 0 ? block.DifficultyAtMining : Difficulty;
        if (block.Hash.Length < blockDifficulty || block.Hash.Substring(0, blockDifficulty) != new string('0', blockDifficulty))
        {
            return false;
        }

        if (block.MerkleRoot != _merkleService.ComputeMerkleRoot(block.Transactions))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Шукає транзакцію за Id у всьому ланцюжку, будує Merkle-доказ і перевіряє його проти MerkleRoot її блоку.
    /// </summary>
    public bool VerifyTransactionInChain(string txId)
    {
        foreach (var block in Chain)
        {
            int index = block.Transactions.FindIndex(t => t.Id.ToString() == txId);
            if (index == -1) continue;

            var proof = _merkleService.BuildProof(block.Transactions, index);
            var txHash = _merkleService.HashTransaction(block.Transactions[index]);
            return _merkleService.VerifyProof(txHash, proof, block.MerkleRoot);
        }
        return false; // транзакції немає в жодному блоці
    }

    public MerkleService MerkleService => _merkleService;

    public void SetMiningMode(MiningMode mode)
    {
        _miningService.CurrentMode = mode;
    }

    public MiningMode GetMiningMode() => _miningService.CurrentMode;

    public async Task<bool> AddBlockAsync(List<Transactions>? transactions = null, MiningMode? mode = null, CancellationToken cancellationToken = default, string? minerAddress = null, bool? checkBalance = null)
    {
        if (transactions == null)
        {
            CleanupExpiredMempoolTransactions();
            transactions = Mempool.PeekTransactionsFair(_maxTransactionsPerBlock);
        }
        bool shouldCheckBalance = checkBalance ?? !string.IsNullOrWhiteSpace(minerAddress);
        var idsInNewBlock = new HashSet<int>();
        var runningTransactions = shouldCheckBalance ? GetAllTransactions() : null;

        foreach (var tx in transactions)
        {
            var (isValid, message) = shouldCheckBalance
                ? _transactionService.ValidateBalance(tx, runningTransactions!)
                : _transactionService.ValidateTransaction(tx);

            if (!isValid)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Помилка] Невалідна транзакція ({message}): {tx.ToRawString()}");
                Console.ResetColor();
                return false;
            }
            if (!idsInNewBlock.Add(tx.Id))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Помилка] Дублювання ID транзакції у новому блоці: {tx.ToRawString()}");
                Console.ResetColor();
                return false;
            }
            if (FindTransactionById(tx.Id) != null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Помилка] Транзакція з таким ID вже існує у блокчейні: {tx.ToRawString()}");
                Console.ResetColor();
                return false;
            }

            runningTransactions?.Add(tx);
        }

        var transactionsCopy = new List<Transactions>(transactions);
        if (!string.IsNullOrWhiteSpace(minerAddress))
        {
            decimal currentReward = GetCurrentReward();
            decimal totalFee = transactionsCopy.Sum(tx => tx.Fee);
            transactionsCopy.Add(Transactions.CreateCoinbaseTransaction(minerAddress, currentReward + totalFee));
        }

        var lastBlock = Chain[Chain.Count - 1];
        var newBlock = new Block
        {
            Index = lastBlock.Index + 1,
            Transactions = transactionsCopy,
            MerkleRoot = _merkleService.ComputeMerkleRoot(transactionsCopy),
            PrevHash = lastBlock.Hash,
            TimeStamp = DateTime.UtcNow,
            Nonce = 0,
            DifficultyAtMining = Difficulty
        };

        await _miningService.MineBlockAsync(newBlock, Difficulty, mode, cancellationToken);
        Chain.Add(newBlock);
        Mempool.RemoveTransactions(transactions);
        AdjustDifficulty();
        return true;
    }

    public async Task CompareAllMiningModesAsync(int difficulty = 5)
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.WriteLine($"\n=== ПОРІВНЯННЯ 4 РЕЖИМІВ МАЙНІНГУ (Однакова складність: Difficulty = {difficulty}) ===");
        Console.ResetColor();

        var fixedTime = new DateTime(2026, 11, 15, 19, 0, 0, DateTimeKind.Utc);
        var sampleTx = new Transactions("Alex", "Bob", 250m) { Id = 999, TimeStamp = fixedTime };

        var sampleTxs = new List<Transactions> { sampleTx };
        var sampleMerkleRoot = _merkleService.ComputeMerkleRoot(sampleTxs);

        Block CreateIdenticalBlock() => new Block
        {
            Index = Chain.Count,
            Transactions = sampleTxs,
            MerkleRoot = sampleMerkleRoot,
            PrevHash = "00000BENCHMARK_BLOCK_2026_ASYNC_TEST",
            TimeStamp = fixedTime,
            Nonce = 0,
            DifficultyAtMining = difficulty
        };

        // 1. CPU 1-Thread
        var bCpu1 = CreateIdenticalBlock();
        await _miningService.MineBlockAsync(bCpu1, difficulty, MiningMode.CpuSingleThread);

        // 2. CPU Multi-Thread
        var bCpuMulti = CreateIdenticalBlock();
        await _miningService.MineBlockAsync(bCpuMulti, difficulty, MiningMode.CpuMultiThread);

        // 3. GPU 1-Stream
        var bGpu1 = CreateIdenticalBlock();
        await _miningService.MineBlockAsync(bGpu1, difficulty, MiningMode.GpuSingleThread);

        // 4. GPU Multi-Stream
        var bGpuMulti = CreateIdenticalBlock();
        await _miningService.MineBlockAsync(bGpuMulti, difficulty, MiningMode.GpuMultiThread);

        decimal tCpu1 = Math.Max(bCpu1.MiningDuration, 0.0001m);
        decimal tCpuM = Math.Max(bCpuMulti.MiningDuration, 0.0001m);
        decimal tGpu1 = Math.Max(bGpu1.MiningDuration, 0.0001m);
        decimal tGpuM = Math.Max(bGpuMulti.MiningDuration, 0.0001m);

        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("=== ПІДСУМКОВА ТАБЛИЦЯ ПОРІВНЯННЯ (Difficulty = " + difficulty + ") ===");
        Console.ResetColor();
        Console.WriteLine($"1. CPU (1 потік, звичайний):         {bCpu1.MiningDuration:F4} с | Nonce: {bCpu1.Nonce} | Базовий час (1.00x)");
        Console.WriteLine($"2. CPU ({Environment.ProcessorCount} потоків, багатопотоковий): {bCpuMulti.MiningDuration:F4} с | Nonce: {bCpuMulti.Nonce} | Прискорення: {Math.Round(tCpu1 / tCpuM, 2)}x швидше за CPU 1-потік");
        Console.WriteLine($"3. GPU (1 потік подачі батчів):      {bGpu1.MiningDuration:F4} с | Nonce: {bGpu1.Nonce} | Прискорення: {Math.Round(tCpu1 / tGpu1, 2)}x швидше за CPU 1-потік");
        Console.WriteLine($"4. GPU (4 паралельні потоки/стріми): {bGpuMulti.MiningDuration:F4} с | Nonce: {bGpuMulti.Nonce} | Прискорення: {Math.Round(tCpu1 / tGpuM, 2)}x швидше за CPU 1-потік ({Math.Round(tGpu1 / tGpuM, 2)}x швидше за GPU 1-потік)");
        Console.WriteLine(new string('-', 85));
    }

    public void PrintDifficultyHistory()
    {
        Console.WriteLine("\n=== Історія складності (Difficulty History) ===");
        foreach (var block in Chain)
        {
            Console.WriteLine(
                $"Блок #{block.Index} | Difficulty: {block.DifficultyAtMining} | " +
                $"Attempts: {block.Attempts} | MiningDuration: {block.MiningDuration} с");
        }
        Console.WriteLine(new string('-', 60));
    }
    public Transactions? FindTransactionById(int transactionId)
    {
        foreach (var block in Chain)
        {
            var transaction = block.Transactions.FirstOrDefault(tx => tx.Id == transactionId);
            if (transaction != null)
            {
                return transaction;
            }
        }
        return null; // Транзакція не знайдена
    }
    //Пошук всіх блоків, де зустрічається ім'я користувача (відправник або отримувач)
    public List<Block> SearchTransactionsByName(string name)
    {
        var matchingBlocks = new List<Block>();

        foreach (var block in Chain)
        {
            if (block.Transactions.Any(tx => tx.From.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                                             tx.To.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                matchingBlocks.Add(block);
            }
        }

        return matchingBlocks;
    }

public List<Block> SearchTransactionsBySender(string name)
    {
        var matchingBlocks = new List<Block>();

        foreach (var block in Chain)
        {
            if (block.Transactions.Any(tx => tx.From.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                matchingBlocks.Add(block);
            }
        }

        return matchingBlocks;
    }

    public List<Block> SearchTransactionsByReceiver(string name)
    {
        var matchingBlocks = new List<Block>();

        foreach (var block in Chain)
        {
            if (block.Transactions.Any(tx => tx.To.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                matchingBlocks.Add(block);
            }
        }

        return matchingBlocks;
    }

    public bool IsValid(out int firstInvalidBlockIndex, out string errorReason)
    {
        for (int i = 0; i < Chain.Count; i++)
        {
            var currentBlock = Chain[i];

            // 1. Перевірка MerkleRoot поточного блоку
            string recalculatedMerkleRoot = _merkleService.ComputeMerkleRoot(currentBlock.Transactions);
            if (currentBlock.MerkleRoot != recalculatedMerkleRoot)
            {
                firstInvalidBlockIndex = currentBlock.Index;
                errorReason = $"Неправильний MerkleRoot у блоці #{currentBlock.Index} (збережений: {currentBlock.MerkleRoot}, перерахований: {recalculatedMerkleRoot})";
                return false;
            }

            // 2. Перевірка правильності Hash поточного блоку
            string recalculatedHash = _hashingService.ComputeBlockHash(currentBlock);
            if (currentBlock.Hash != recalculatedHash)
            {
                firstInvalidBlockIndex = currentBlock.Index;
                errorReason = $"Неправильний Hash у блоці #{currentBlock.Index} (збережений: {currentBlock.Hash}, перерахований: {recalculatedHash})";
                return false;
            }

            // 2. Перевірка зв'язку через PreviousHash (для всіх блоків після Genesis)
            if (i > 0)
            {
                var previousBlock = Chain[i - 1];
                if (currentBlock.PreviousHash != previousBlock.Hash)
                {
                    firstInvalidBlockIndex = currentBlock.Index;
                    errorReason = $"Порушений зв'язок PreviousHash у блоці #{currentBlock.Index} (вказує на: {currentBlock.PreviousHash}, а Hash блоку #{previousBlock.Index}: {previousBlock.Hash})";
                    return false;
                }
            }
        }

        firstInvalidBlockIndex = -1;
        errorReason = string.Empty;
        return true;
    }

    public bool IsValid()
    {
        bool valid = IsValid(out int invalidIndex, out string reason);
        if (valid)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("[IsValid] Blockchain валідний! Усі Hash та зв'язки PreviousHash коректні.");
            Console.ResetColor();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[IsValid] УВАГА! Blockchain пошкоджений! Перший неправильний блок: #{invalidIndex}");
            Console.WriteLine($"[IsValid] Причина: {reason}");
            Console.ResetColor();
        }
        return valid;
    }

    public bool AuditBlockchain()
    {
        var issues = new List<(int BlockIndex, string Reason)>();
        var seenTransactionIds = new Dictionary<int, int>(); // txId -> first block index
        var userOperationCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        int totalTransactions = 0;
        decimal totalTransferAmount = 0m;

        for (int i = 0; i < Chain.Count; i++)
        {
            var currentBlock = Chain[i];

            // 1. Перевірка MerkleRoot кожного блоку
            string recalculatedMerkleRoot = _merkleService.ComputeMerkleRoot(currentBlock.Transactions);
            if (currentBlock.MerkleRoot != recalculatedMerkleRoot)
            {
                issues.Add((
                    currentBlock.Index,
                    $"Порушення цілісності MerkleRoot (збережений: {currentBlock.MerkleRoot}, перерахований: {recalculatedMerkleRoot})"
                ));
            }

            // 2. Перевірка Hash кожного блоку
            string recalculatedHash = _hashingService.ComputeBlockHash(currentBlock);
            if (currentBlock.Hash != recalculatedHash)
            {
                issues.Add((
                    currentBlock.Index,
                    $"Порушення цілісності Hash (збережений: {currentBlock.Hash}, перерахований: {recalculatedHash})"
                ));
            }

            // 2. Перевірка правильності PreviousHash (для блоків після Genesis)
            if (i > 0)
            {
                var previousBlock = Chain[i - 1];
                if (currentBlock.PreviousHash != previousBlock.Hash)
                {
                    issues.Add((
                        currentBlock.Index,
                        $"Неправильний PreviousHash (вказує на: {currentBlock.PreviousHash}, очікувався Hash блоку #{previousBlock.Index}: {previousBlock.Hash})"
                    ));
                }
            }

            // 3. Перевірка валідності усіх транзакцій та відсутності дублювання Transaction Id
            foreach (var tx in currentBlock.Transactions)
            {
                totalTransactions++;
                totalTransferAmount += tx.Amount;

                if (!string.IsNullOrWhiteSpace(tx.From))
                {
                    userOperationCounts[tx.From] = userOperationCounts.GetValueOrDefault(tx.From) + 1;
                }
                if (!string.IsNullOrWhiteSpace(tx.To))
                {
                    userOperationCounts[tx.To] = userOperationCounts.GetValueOrDefault(tx.To) + 1;
                }

                var (txValid, txMessage) = _transactionService.ValidateTransaction(tx);
                if (!txValid)
                {
                    issues.Add((
                        currentBlock.Index,
                        $"Невалідна транзакція ID #{tx.Id} ({tx.From} -> {tx.To}, Amount: {tx.Amount}): {txMessage}"
                    ));
                }

                if (seenTransactionIds.TryGetValue(tx.Id, out int firstBlockIndex))
                {
                    issues.Add((
                        currentBlock.Index,
                        $"Дублювання Transaction Id #{tx.Id} (вже використовувався у блоці #{firstBlockIndex})"
                    ));
                }
                else
                {
                    seenTransactionIds[tx.Id] = currentBlock.Index;
                }
            }
        }

        string topUserInfo = "Немає операцій";
        if (userOperationCounts.Count > 0)
        {
            var topUser = userOperationCounts.OrderByDescending(kv => kv.Value).First();
            topUserInfo = $"{topUser.Key} ({topUser.Value} операцій)";
        }

        bool isValid = issues.Count == 0;

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("===========================================================================");
        Console.WriteLine("                         ЗВІТ BLOCKCHAIN AUDIT");
        Console.WriteLine("===========================================================================");
        Console.ResetColor();
        Console.WriteLine($"  Кількість блоків:                      {Chain.Count}");
        Console.WriteLine($"  Загальна кількість транзакцій:         {totalTransactions}");
        Console.WriteLine($"  Загальна сума переказів:               {totalTransferAmount:F2}");
        Console.WriteLine($"  Найактивніший користувач:              {topUserInfo}");

        if (isValid)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("  Результат перевірки Blockchain:        ВАЛІДНИЙ (порушень не виявлено)");
            Console.ResetColor();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  Результат перевірки Blockchain:        ПОШКОДЖЕНИЙ (виявлено порушень: {issues.Count})");
            Console.WriteLine("\n  Деталі виявлених проблем:");
            foreach (var (blockIndex, reason) in issues)
            {
                Console.WriteLine($"   [!] Блок #{blockIndex}: {reason}");
            }
            Console.ResetColor();
        }

        Console.WriteLine("===========================================================================");
        return isValid;
    }

    public bool IsChainValid()
    {
        for (int i = 1; i < Chain.Count; i++)
        {
            if (!ValidateBlock(Chain[i], Chain.Take(i).ToList()))
            {
                return false;
            }
        }

        return true;
    }

    public bool ValidateExternalChain(List<Block> candidateChain)
    {
        if (candidateChain == null || candidateChain.Count == 0)
        {
            return false;
        }

        var genesis = candidateChain[0];
        if (genesis.Index != 0 || genesis.PrevHash != "0" || genesis.Hash != _hashingService.ComputeBlockHash(genesis))
        {
            return false;
        }

        for (int i = 1; i < candidateChain.Count; i++)
        {
            if (!ValidateBlock(candidateChain[i], candidateChain.Take(i).ToList()))
            {
                return false;
            }
        }

        return true;
    }

    public bool TryLoadChain(List<Block> loadedChain)
    {
        if (!ValidateExternalChain(loadedChain))
        {
            return false;
        }

        Chain = loadedChain;

        foreach (var block in Chain)
        {
            if (block.Transactions != null)
            {
                foreach (var tx in block.Transactions)
                {
                    Transactions.SyncNextId(tx.Id);
                }
            }
        }

        AdjustDifficulty();
        return true;
    }

    public bool ReplaceChain(List<Block> candidateChain)
    {
        if (candidateChain == null || candidateChain.Count <= Chain.Count)
        {
            return false;
        }

        if (!ValidateExternalChain(candidateChain))
        {
            return false;
        }

        Chain = candidateChain;

        foreach (var block in Chain)
        {
            if (block.Transactions != null)
            {
                foreach (var tx in block.Transactions)
                {
                    Transactions.SyncNextId(tx.Id);
                }
            }
        }

        RevalidateMempool();
        AdjustDifficulty();
        return true;
    }

    public (string Status, Transactions? Transaction, Block? Block, int Confirmations) SearchTransactionById(int txId)
    {
        for (int i = 0; i < Chain.Count; i++)
        {
            var block = Chain[i];
            var tx = block.Transactions.FirstOrDefault(t => t.Id == txId);
            if (tx != null)
            {
                int confirmations = Chain.Count - i;
                return ("Confirmed", tx, block, confirmations);
            }
        }

        Mempool.RemoveExpiredTransactions();
        var pendingTx = Mempool.Pending.FirstOrDefault(t => t.Id == txId);
        if (pendingTx != null)
        {
            return ("InMempool", pendingTx, null, 0);
        }

        return ("NotFound", null, null, 0);
    }

    public Block? FindFirstInvalidBlock()
    {
        for (int i = 0; i < Chain.Count; i++)
        {
            var currentBlock = Chain[i];

            // 1. Перевірка MerkleRoot поточного блоку
            string recalculatedMerkleRoot = _merkleService.ComputeMerkleRoot(currentBlock.Transactions);
            if (currentBlock.MerkleRoot != recalculatedMerkleRoot)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Порушення!] Перший пошкоджений блок: #{currentBlock.Index}");
                Console.WriteLine($"Причина: Неправильний MerkleRoot (збережений: {currentBlock.MerkleRoot}, перерахований: {recalculatedMerkleRoot})");
                Console.ResetColor();
                return currentBlock;
            }

            // 2. Перевірка хешу поточного блоку
            string recalculatedHash = _hashingService.ComputeBlockHash(currentBlock);
            if (currentBlock.Hash != recalculatedHash)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Порушення!] Перший пошкоджений блок: #{currentBlock.Index}");
                Console.WriteLine($"Причина: Неправильний Hash (збережений: {currentBlock.Hash}, перерахований: {recalculatedHash})");
                Console.ResetColor();
                return currentBlock;
            }

            // 2. Перевірка PreviousHash (для блоків починаючи з #1)
            if (i > 0)
            {
                var previousBlock = Chain[i - 1];
                if (currentBlock.PrevHash != previousBlock.Hash)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Порушення!] Перший пошкоджений блок: #{currentBlock.Index}");
                    Console.WriteLine($"Причина: Порушений PrevHash (вказує на: {currentBlock.PrevHash}, а хеш блоку #{previousBlock.Index}: {previousBlock.Hash})");
                    Console.ResetColor();
                    return currentBlock;
                }
            }

            // 3. Перевірка Proof of Work за DifficultyAtMining (а не за поточною Difficulty!)
            string target = new string('0', currentBlock.DifficultyAtMining);
            if (!currentBlock.Hash.StartsWith(target))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Порушення!] Перший пошкоджений блок: #{currentBlock.Index}");
                Console.WriteLine($"Причина: Невідповідність Proof of Work (хеш '{currentBlock.Hash}' не починається з '{target}', DifficultyAtMining = {currentBlock.DifficultyAtMining})");
                Console.ResetColor();
                return currentBlock;
            }
        }

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("[OK] Всі блоки валідні, порушень не знайдено.");
        Console.ResetColor();
        return null;
    }

    public void RecalculateBlockHashManually(int index)
    {
        if (index >= 0 && index < Chain.Count)
        {
            Chain[index].Hash = _hashingService.ComputeBlockHash(Chain[index]);
        }
    }
}
