using System;

namespace Models
{
    public enum TicketOrderStatus
    {
        PendingConfirmation,
        Paid,
        NotFound
    }

    public class TicketOrder
    {
        public int OrderId { get; }
        public string ConcertName { get; }
        public string BuyerName { get; }
        public string BuyerAddress { get; }
        public string BoxOfficeAddress { get; }
        public decimal Price { get; }
        public decimal Fee { get; }
        public int PaymentTransactionId { get; }
        public string? TicketNumber { get; internal set; }
        public int? ConfirmedBlockIndex { get; internal set; }
        public DateTime CreatedAt { get; }

        public TicketOrder(
            int orderId,
            string concertName,
            string buyerName,
            string buyerAddress,
            string boxOfficeAddress,
            decimal price,
            decimal fee,
            int paymentTransactionId)
        {
            OrderId = orderId;
            ConcertName = concertName;
            BuyerName = buyerName;
            BuyerAddress = buyerAddress;
            BoxOfficeAddress = boxOfficeAddress;
            Price = price;
            Fee = fee;
            PaymentTransactionId = paymentTransactionId;
            CreatedAt = DateTime.UtcNow;
        }
    }
}
