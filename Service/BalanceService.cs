using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BlockChainP33;

namespace Service
{
    public class BalanceService
    {
        public decimal GetBalance(string address, List<Models.Transactions> transactions, List<Models.Transactions>? pendingTransactions = null)
        {
            decimal balance = 0;

            foreach (var transaction in transactions)
            {
                if (string.Equals(transaction.To, address, StringComparison.OrdinalIgnoreCase))
                {
                    balance += transaction.Amount;
                }
                if (string.Equals(transaction.From, address, StringComparison.OrdinalIgnoreCase))
                {
                    balance -= (transaction.Amount + transaction.Fee);
                }
            }

            // Віднімаємо вихідні транзакції в очікуванні (мемпул),
            // щоб не можна було витратити одні й ті самі кошти двічі до майнінгу
            if (pendingTransactions != null)
            {
                foreach (var pendingTx in pendingTransactions)
                {
                    if (string.Equals(pendingTx.From, address, StringComparison.OrdinalIgnoreCase))
                    {
                        balance -= (pendingTx.Amount + pendingTx.Fee);
                    }
                }
            }

            return balance;
        }

        public bool HasSufficientBalance(string address, decimal amount, List<Models.Transactions> transactions, List<Models.Transactions>? pendingTransactions = null)
        {
            return HasSufficientBalance(address, amount, 0m, transactions, pendingTransactions);
        }

        public bool HasSufficientBalance(string address, decimal amount, decimal fee, List<Models.Transactions> transactions, List<Models.Transactions>? pendingTransactions = null)
        {
            if (amount <= 0 || fee < 0) return false;
            decimal total = amount + fee;
            decimal balance = GetBalance(address, transactions, pendingTransactions);
            return balance >= total;
        }

        public bool HasSufficientBalance(string address, decimal amount, List<Block> chain, List<Models.Transactions>? mempool = null)
        {
            var allTransactions = chain.SelectMany(b => b.Transactions).ToList();
            return HasSufficientBalance(address, amount, 0m, allTransactions, mempool);
        }
          public (decimal Confirmed, decimal Reserved, decimal Available) GetWalletBalances(
                string address,
                List<Models.Transactions> confirmedTransactions,
                IReadOnlyList<Models.Transactions> pendingTransactions)
            {
                decimal confirmed = GetBalance(address, confirmedTransactions, null);
                decimal reserved = 0m;

                foreach (var tx in pendingTransactions)
                {
                    if (string.Equals(tx.From, address, StringComparison.OrdinalIgnoreCase))
                    {
                        reserved += tx.Amount + tx.Fee;
                    }
                }

                decimal available = confirmed - reserved;
                return (confirmed, reserved, available);
            }
    }
}