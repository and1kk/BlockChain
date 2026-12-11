# ДЗ №10 — Merkle-докази (Merkle proof) та `VerifyTransactionInChain`

## Що реалізовано

### [`Service/MerkleService.cs`](../Service/MerkleService.cs)
- `record MerkleProofStep(string Hash, bool IsLeft)` — один крок доказу: хеш сусіда і з якого боку він стоїть.
- `BuildTreeLevels(txs)` — усі рівні дерева (листки → корінь), для виведення.
- `BuildProof(txs, index)` — іде від листка до кореня; на кожному рівні бере сусіда (`index ^ 1`) і запам'ятовує його хеш та сторону. Якщо сусіда немає (непарний вузол піднімається вгору без хешування — так само, як у `ComputeMerkleRoot`), крок пропускається.
- `VerifyProof(txHash, proof, merkleRoot)` — з хешу транзакції послідовно хешує `сусід+поточний` або `поточний+сусід` і порівнює результат з `MerkleRoot`.

### [`BlockChain.cs`](../BlockChain.cs) — рівень 2
```csharp
public bool VerifyTransactionInChain(string txId)
{
    foreach (var block in Chain)
    {
        int index = block.Transactions.FindIndex(t => t.Id.ToString() == txId);
        if (index == -1) continue;
        var proof  = _merkleService.BuildProof(block.Transactions, index);
        var txHash = _merkleService.HashTransaction(block.Transactions[index]);
        return _merkleService.VerifyProof(txHash, proof, block.MerkleRoot);
    }
    return false;
}
```
`Transactions.Id` має тип `int`, тому порівнюємо `Id.ToString() == txId`.
Перевірка робиться проти **збереженого** `block.MerkleRoot`, тож підміна даних транзакції в блоці дає `false`.

### [`Program.cs`](../Program.cs)
- Меню **17** — демо рівня 1 (`maxTransactionsPerBlock` = 4, 2, 1).
- Меню **18** — виклик `VerifyTransactionInChain(id)`.

## Рівень 1 — результат
У блоці `maxTransactionsPerBlock` транзакцій (1 coinbase + решта звичайних).

| Транзакцій у блоці | Висота дерева | Довжина доказу |
|---|---|---|
| 4 | 2 | 2 |
| 2 | 1 | 1 |
| 1 | 0 | **0 (порожній)** |

Довжина доказу = висота дерева ≈ log₂(N): кожен рівень додає один хеш-сусід.

**Чому для однієї транзакції доказ порожній.** Для одного листка дерево складається з одного вузла: листок = корінь, тобто `MerkleRoot = Hash(tx)`. Підніматися немає куди, сусідів немає, тому доказ — порожній список. Перевірка вироджується в пряме порівняння `Hash(tx) == MerkleRoot`, що й є правильним доказом: корінь однозначно визначається єдиною транзакцією.

![Рівень 1](01_level1_merkle_tree_4_2_1.png)

## Рівень 2 — результат
Існуюча транзакція → `true` («доказ коректний»), неіснуюча (9999) → `false`.

![Рівень 2](02_level2_verify_transaction_in_chain.png)
