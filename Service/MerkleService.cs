using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33;
using Models;

namespace Service
{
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
    }
}
