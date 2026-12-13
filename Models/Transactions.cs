using System;
using System.Collections.Generic;
using System.Text;

namespace Models
{
    public class Transactions
    {
        private static int _nextId = 1;
        public int Id { get; set; }
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime TimeStamp { get; set; }
        public byte[] PublicKey { get; set; } = Array.Empty<byte>();
        public byte[] Signature { get; set; } = Array.Empty<byte>();
        public bool isCoinbase { get; set; } = false;
        public decimal Fee { get; set; } = 0;

        public Transactions()
        {
        }

        public Transactions(string from, string to, decimal amount, byte[]? publicKey = null, decimal fee = 0)
        {
            Id = _nextId++;
            From = from;
            To = to;
            Amount = amount;
            TimeStamp = DateTime.UtcNow;
            PublicKey = publicKey ?? Array.Empty<byte>();
            isCoinbase = false;
            Fee = fee;
        }
        public static void SyncNextId(int observedId)
        {
            if (observedId >= _nextId)
            {
                _nextId = observedId + 1;
            }
        }

        public static Transactions CreateCoinbaseTransaction(string minerAddress, decimal amount)
        {
            var tx = new Transactions("Coinbase", minerAddress, amount);
            tx.isCoinbase = true;
            return tx;
        }
        public string ToRawString()
        {
            return $"{Id}|{From}|{To}|{Amount}|{Fee}|{TimeStamp}";
        }

        public override string ToString()
        {
            return $"From: {From}, To: {To}, Amount: {Amount}, Fee: {Fee}, TimeStamp: {TimeStamp}";
        }

        // Метод для отримання даних транзакції у вигляді масиву байтів, які будуть підписані відправником
        public byte[] GetDataToSign()
        {
            string dataToSign = $"{From}|{To}|{Amount}|{Fee}|{TimeStamp}|{Id}";
            return Encoding.UTF8.GetBytes(dataToSign);
        }
    }
}
