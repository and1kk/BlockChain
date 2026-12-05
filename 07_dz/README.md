# ДЗ №7 — Статистика майнінгу (підрахунок створених монет із Coinbase-транзакцій)

Реалізація команди меню **«Статистика майнінгу»**, яка проходить по всіх блоках блокчейну, підсумовує суми з **Coinbase-транзакцій** та виводить загальну кількість монет, створених у всьому блокчейні (`BlockChainP33`, C# / .NET 10).

---

## Реалізований функціонал

### 1. Метод `GetMiningStatistics()` у [`BlockChain.cs`](../BlockChain.cs)
Проходить по кожному блоку в `Chain` і підсумовує виключно Coinbase-транзакції (`tx.isCoinbase == true`), окремо фіксуючи кількість та обсяг звичайних переказів між гаманцями:
```csharp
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
```

### 2. Вивід статистики у [`DisplayService.cs`](../DisplayService.cs)
Метод `DisplayMiningStatistics(BlockChain blockChain)` виводить:
- загальну кількість блоків у блокчейні;
- кількість Coinbase-транзакцій та деталізацію винагород по кожному блоку;
- кількість і суму звичайних переказів між гаманцями;
- **загальну кількість створених монет у всьому блокчейні**.

### 3. Команди меню у [`Program.cs`](../Program.cs)
- Пункт **`9`** — `Статистика майнінгу (створені монети з Coinbase-транзакцій)` для поточного блокчейну.
- Пункт **`10`** — `[ДЗ #7] Демо: Статистика майнінгу (2 блоки по 10 монет + переказ)` — автоматична перевірка вимог завдання.

---

## Перевірка сценарію
1. Замайнено **2 блоки** з винагородою по **10 монет** (`Alice`) → статистика показує **`20.00 монет`**.
2. Виконано звичайний переказ **`Alice -> Bob` на `7.00 монет`** (баланси стали: `Alice = 13.00`, `Bob = 7.00`).
3. Повторна перевірка «Статистики майнінгу» підтверджує: **загальна кількість створених монет залишилася незмінною — `20.00 монет`**, адже звичайний переказ лише перерозподіляє наявні кошти, а нові монети створюються виключно Coinbase-транзакціями.

---

## Скріншот реального виконання (`07_dz/`)

![Mining Statistics Demo](./01_mining_statistics_demo.png)
