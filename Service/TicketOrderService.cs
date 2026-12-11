using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33;
using Models;

namespace Service
{
    public class TicketOrderService
    {
        private readonly List<TicketOrder> _orders = new();
        private int _nextOrderId = 1;
        private int _nextTicketNumber = 1;

        public record TicketOrderCheckResult(
            TicketOrder Order,
            TicketOrderStatus Status,
            string StatusText,
            string? TicketNumber,
            int? ConfirmedBlockIndex,
            bool NewlyIssued);

        public IReadOnlyList<TicketOrder> Orders => _orders.AsReadOnly();
        public int IssuedTicketsCount => _orders.Count(o => !string.IsNullOrEmpty(o.TicketNumber));

        public TicketOrder CreateOrder(
            string concertName,
            string buyerName,
            string buyerAddress,
            string boxOfficeAddress,
            decimal price,
            decimal fee,
            int paymentTransactionId)
        {
            var order = new TicketOrder(
                _nextOrderId++,
                concertName,
                buyerName,
                buyerAddress,
                boxOfficeAddress,
                price,
                fee,
                paymentTransactionId);

            _orders.Add(order);
            return order;
        }

        public TicketOrder? GetOrderById(int orderId)
        {
            return _orders.FirstOrDefault(o => o.OrderId == orderId);
        }

        public TicketOrderCheckResult CheckOrder(TicketOrder order, BlockChain blockChain)
        {
            blockChain.CleanupExpiredMempoolTransactions(printLog: false);

            foreach (var block in blockChain.Chain)
            {
                var confirmedTx = block.Transactions.FirstOrDefault(tx =>
                    !tx.isCoinbase &&
                    tx.Id == order.PaymentTransactionId &&
                    string.Equals(tx.To, order.BoxOfficeAddress, StringComparison.OrdinalIgnoreCase) &&
                    tx.Amount == order.Price);

                if (confirmedTx != null)
                {
                    bool newlyIssued = false;
                    if (string.IsNullOrEmpty(order.TicketNumber))
                    {
                        order.TicketNumber = $"TKT-{_nextTicketNumber++:D4}";
                        newlyIssued = true;
                    }

                    order.ConfirmedBlockIndex = block.Index;
                    return new TicketOrderCheckResult(
                        order,
                        TicketOrderStatus.Paid,
                        "Оплачено",
                        order.TicketNumber,
                        block.Index,
                        newlyIssued);
                }
            }

            bool inMempool = blockChain.Mempool.Pending.Any(tx => tx.Id == order.PaymentTransactionId);
            if (inMempool)
            {
                return new TicketOrderCheckResult(
                    order,
                    TicketOrderStatus.PendingConfirmation,
                    "Очікує підтвердження",
                    null,
                    null,
                    false);
            }

            return new TicketOrderCheckResult(
                order,
                TicketOrderStatus.NotFound,
                "Платіж не знайдено",
                null,
                null,
                false);
        }

        public List<TicketOrderCheckResult> CheckAllOrders(BlockChain blockChain)
        {
            return _orders.Select(order => CheckOrder(order, blockChain)).ToList();
        }
    }
}
