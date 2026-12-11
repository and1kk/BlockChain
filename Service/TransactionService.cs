using System;
using BlockChainP33;
using Models;
using WalletApp;

namespace Service
{
    public class TransactionService
    {
        private readonly WalletService _walletService = new WalletService();
        private readonly BalanceService _balanceService = new BalanceService();
        public Transactions CreateTransaction(string from, string to, decimal amount, decimal fee, Wallet wallet)
        {
            var tx = new Transactions(from, to, amount, wallet.PublicKey, fee);
            tx.Signature = wallet.Sign(tx.GetDataToSign());

            var validationResult = ValidateTransaction(tx);
            if (!validationResult.isValid)
            {
                throw new ArgumentException(validationResult.errorMessage);
            }

            return tx;
        }

        public Transactions CreateTransaction(string from, string to, decimal amount, Wallet wallet)
            => CreateTransaction(from, to, amount, 0m, wallet);

        public (bool isValid, string errorMessage) ValidateTransactionBalance(Transactions transaction, List<Block> chain, List<Transactions>? mempool = null)
        {
            var validationResult = ValidateTransaction(transaction);

            if (!validationResult.isValid)
            {
                return validationResult;
            }

            if (transaction.isCoinbase)
            {
                return (true, string.Empty);
            }

            if (!_balanceService.HasSufficientBalance(transaction.From, transaction.Amount + transaction.Fee, chain, mempool))
            {
                return (false, "Insufficient balance for the transaction.");
            }

            return (true, string.Empty);
        }

        public (bool isValid, string errorMessage) ValidateBalance(Transactions transaction, List<Transactions> allTransactions, List<Transactions>? pendingTransactions = null)
        {
            if (transaction.isCoinbase)
            {
                return (true, string.Empty);
            }

            decimal totalCost = transaction.Amount + transaction.Fee;
            if (!_balanceService.HasSufficientBalance(transaction.From, transaction.Amount, transaction.Fee, allTransactions, pendingTransactions))
            {
                decimal currentBalance = _balanceService.GetBalance(transaction.From, allTransactions, pendingTransactions);
                return (false, $"Insufficient balance for {transaction.From} (available balance: {currentBalance}, required: {totalCost} = {transaction.Amount} + {transaction.Fee} fee).");
            }

            return ValidateTransaction(transaction);
        }

        public (bool isValid, string errorMessage) ValidateTransaction(Transactions transaction)
        {
            if (transaction.isCoinbase)
            {
                if (!WalletService.IsValidAddress(transaction.To))
                {
                    return (false, "Invalid miner recipient address for coinbase transaction.");
                }
                if (transaction.Amount <= 0)
                {
                    return (false, "Coinbase reward amount must be greater than zero.");
                }
                return (true, string.Empty);
            }

            if (!WalletService.IsValidAddress(transaction.From))
            {
                return (false, "Invalid sender address.");
            }
            if (!WalletService.IsValidAddress(transaction.To))
            {
                return (false, "Invalid recipient address.");
            }
            // if (string.Equals(transaction.From, transaction.To, StringComparison.OrdinalIgnoreCase))
            // {
            //     return (false, "Sender and recipient addresses cannot be the same.");
            // }
            if (transaction.Amount <= 0)
            {
                return (false, "Transaction amount must be greater than zero.");
            }
            if (transaction.Fee < 0)
            {
                return (false, "Transaction fee cannot be negative.");
            }
            if (transaction.Fee > transaction.Amount)
            {
                return (false, "Transaction fee cannot be greater than the transaction amount.");
            }
            if (transaction.PublicKey == null || transaction.PublicKey.Length == 0)
            {
                return (false, "Public key is required.");
            }
            string expectedAddress = _walletService.GetAddress(transaction.PublicKey);
            if (!string.Equals(transaction.From, expectedAddress, StringComparison.OrdinalIgnoreCase))
            {
                return (false, $"Sender address '{transaction.From}' does not match public key address '{expectedAddress}'.");
            }
            if (transaction.Signature == null || transaction.Signature.Length == 0)
            {
                return (false, "Signature is required.");
            }
            if (!_walletService.VerifySignature(transaction.GetDataToSign(), transaction.Signature, transaction.PublicKey))
            {
                return (false, "Invalid signature.");
            }
            return (true, string.Empty);
        }
    }
}
