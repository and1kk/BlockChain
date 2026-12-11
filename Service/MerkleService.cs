using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33;
using Models;

namespace Service
{
    /// <summary>Один крок Merkle-доказу: хеш сусіда та його позиція (ліворуч/праворуч).</summary>
    public record MerkleProofStep(string Hash, bool IsLeft);

    public class MerkleService
    {
        private readonly HashingService _hashingService;

        public MerkleService(HashingService? hashingService = null)
        {
            _hashingService = hashingService ?? new HashingService();
        }

        public string ComputeMerkleRoot(List<Transactions> transactions)
        {
            var transactionHashes = transactions.Select(t => _hashingService.ComputeHash(t.ToRawString())).ToList(); 
            if (transactionHashes.Count == 0)
                return string.Empty;

            while (transactionHashes.Count > 1)
            {
                var newLevel = new List<string>();
                for (int i = 0; i < transactionHashes.Count; i += 2)
                {
                    if (i + 1 < transactionHashes.Count)
                    {
                    
                        var combinedHash = _hashingService.ComputeHash(transactionHashes[i] + transactionHashes[i + 1]);
                        newLevel.Add(combinedHash);
                    }
                    else
                    {
          
                        newLevel.Add(transactionHashes[i]);
                    }
                }
                transactionHashes = newLevel;
            }

            return transactionHashes[0];
        }

        public string HashTransaction(Transactions tx) => _hashingService.ComputeHash(tx.ToRawString());

        /// <summary>Усі рівні дерева: [0] = листки (хеші транзакцій), останній = корінь.</summary>
        public List<List<string>> BuildTreeLevels(List<Transactions> transactions)
        {
            var levels = new List<List<string>>();
            if (transactions.Count == 0) return levels;

            var level = transactions.Select(HashTransaction).ToList();
            levels.Add(level);
            while (level.Count > 1)
            {
                var next = new List<string>();
                for (int i = 0; i < level.Count; i += 2)
                    next.Add(i + 1 < level.Count
                        ? _hashingService.ComputeHash(level[i] + level[i + 1])
                        : level[i]); // непарний вузол піднімається вгору без змін (як у ComputeMerkleRoot)
                levels.Add(next);
                level = next;
            }
            return levels;
        }

        /// <summary>Будує Merkle-доказ для транзакції з індексом <paramref name="index"/>.</summary>
        public List<MerkleProofStep> BuildProof(List<Transactions> transactions, int index)
        {
            if (index < 0 || index >= transactions.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            var proof = new List<MerkleProofStep>();
            var levels = BuildTreeLevels(transactions);
            for (int l = 0; l < levels.Count - 1; l++) // корінь (останній рівень) пропускаємо
            {
                var level = levels[l];
                int sibling = index % 2 == 0 ? index + 1 : index - 1;
                if (sibling < level.Count) // у непарного вузла немає сусіда -> кроку немає
                    proof.Add(new MerkleProofStep(level[sibling], IsLeft: sibling < index));
                index /= 2;
            }
            return proof;
        }

        /// <summary>Перевіряє доказ: від хешу листка піднімаємось до кореня і порівнюємо з merkleRoot.</summary>
        public bool VerifyProof(string txHash, List<MerkleProofStep> proof, string merkleRoot)
        {
            string current = txHash;
            foreach (var step in proof)
                current = step.IsLeft
                    ? _hashingService.ComputeHash(step.Hash + current)
                    : _hashingService.ComputeHash(current + step.Hash);
            return current == merkleRoot;
        }
    }
}
