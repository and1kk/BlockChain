using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Service;

namespace Models
{
    public class Mempool
    {
        private readonly List<Transactions> _transactions;
        private readonly Dictionary<int, DateTime> _addedAt;
        private readonly TransactionService _transactionService;

        public TimeSpan TransactionTtl { get; }
        public int RemovedExpiredCount { get; private set; }
        public int LastRemovedExpiredCount { get; private set; }

        public Mempool(TransactionService transactionService, TimeSpan? transactionTtl = null)
        {
            _transactions = new List<Transactions>();
            _addedAt = new Dictionary<int, DateTime>();
            _transactionService = transactionService;
            TransactionTtl = transactionTtl ?? TimeSpan.FromSeconds(60);
        }

        public int Count => _transactions.Count;

        // Повертає список транзакцій у мемпулі у вигляді IReadOnlyList, щоб запобігти зміні колекції ззовні
        public IReadOnlyList<Transactions> Pending => _transactions.AsReadOnly();

        // Очищає мемпул від транзакцій, які очікують підтвердження понад TransactionTtl (за замовчуванням 60 секунд)
        public List<Transactions> RemoveExpiredTransactions()
        {
            var now = DateTime.UtcNow;
            var expired = new List<Transactions>();

            for (int i = _transactions.Count - 1; i >= 0; i--)
            {
                var tx = _transactions[i];
                if (_addedAt.TryGetValue(tx.Id, out var addedTime) && (now - addedTime) > TransactionTtl)
                {
                    expired.Add(tx);
                    _transactions.RemoveAt(i);
                    _addedAt.Remove(tx.Id);
                }
            }

            expired.Reverse();
            LastRemovedExpiredCount = expired.Count;
            RemovedExpiredCount += expired.Count;

            return expired;
        }

        public TimeSpan GetWaitingTime(Transactions transaction)
        {
            if (_addedAt.TryGetValue(transaction.Id, out var addedTime))
            {
                var elapsed = DateTime.UtcNow - addedTime;
                return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
            }

            return TimeSpan.Zero;
        }

        public IReadOnlyList<(Transactions Transaction, TimeSpan WaitingTime, TimeSpan RemainingTime)> GetPendingWithWaitingTime()
        {
            var now = DateTime.UtcNow;
            var result = new List<(Transactions, TimeSpan, TimeSpan)>(_transactions.Count);

            foreach (var tx in _transactions)
            {
                var waiting = _addedAt.TryGetValue(tx.Id, out var addedTime)
                    ? now - addedTime
                    : TimeSpan.Zero;

                if (waiting < TimeSpan.Zero)
                    waiting = TimeSpan.Zero;

                var remaining = TransactionTtl - waiting;
                if (remaining < TimeSpan.Zero)
                    remaining = TimeSpan.Zero;

                result.Add((tx, waiting, remaining));
            }

            return result;
        }

        // Метод для додавання транзакції до мемпулу. Перш ніж додати транзакцію, метод очищає прострочені транзакції
        // та перевіряє валідність за допомогою сервісу TransactionService.
        public (bool isValid, string errorMessage) AddTransaction(Transactions transaction)
        {
            RemoveExpiredTransactions();

            var validationResult = _transactionService.ValidateTransaction(transaction);
            if (!validationResult.isValid)
            {
                return (false, validationResult.errorMessage);
            }

            if (_transactions.Any(t => t.Id == transaction.Id))
            {
                return (false, "Transaction already exists in the mempool.");
            }

            _transactions.Add(transaction);
            _addedAt[transaction.Id] = DateTime.UtcNow;
            return (true, string.Empty);
        }

        public List<Transactions> PeekTransactions(int max)
        {
            return _transactions.OrderByDescending(tx => tx.Fee).Take(max).ToList();
        }

        // Справедливий вибір транзакцій (Round-Robin): по 1 від кожного відправника, потім решта по колу
        public List<Transactions> PeekTransactionsFair(int max)
        {
            return _transactions
                .GroupBy(t => t.From, StringComparer.OrdinalIgnoreCase)
                .SelectMany(g => g.Select((tx, index) => (tx, index)))
                .OrderBy(x => x.index)
                .Select(x => x.tx)
                .Take(max)
                .ToList();
        }

        public void RemoveTransactions(List<Transactions> transactions)
        {
            var idsToRemove = new HashSet<int>(transactions.Select(t => t.Id));
            _transactions.RemoveAll(t => idsToRemove.Contains(t.Id));
            foreach (var id in idsToRemove)
            {
                _addedAt.Remove(id);
            }
        }
    }
}
