using System.Collections.Concurrent;
using System.Text.Json;
using WcsEngine.Data;
using WcsEngine.Persistence;
using WcsEngine.Balance;
using WcsEngine.Core;

namespace WcsEngine.Economy;

public class MonetizationManager
{
    private readonly BalanceProvider _balance;
    private readonly IWcsStorage? _storage;
    private readonly EventBus _eventBus;
    private readonly string _serverId;

    // Store items and purchases
    private readonly ConcurrentDictionary<string, StoreItem> _storeItems = new();
    private readonly ConcurrentDictionary<ulong, List<Purchase>> _playerPurchases = new();
    private readonly ConcurrentDictionary<ulong, VipStatus> _vipPlayers = new();

    // Premium currencies
    private readonly ConcurrentDictionary<ulong, int> _playerCredits = new();
    private readonly ConcurrentDictionary<ulong, int> _playerPremiumTokens = new();

    private readonly Timer _vipUpdateTimer;

    public MonetizationManager(BalanceProvider balance, IWcsStorage? storage, EventBus eventBus, string serverId)
    {
        _balance = balance;
        _storage = storage;
        _eventBus = eventBus;
        _serverId = serverId;

        // Initialize store items
        InitializeStore();

        // Update VIP status every hour
        _vipUpdateTimer = new Timer(UpdateVipStatuses, null, TimeSpan.FromHours(1), TimeSpan.FromHours(1));

        Console.WriteLine("[Monetization] Fair monetization system initialized");
    }

    private void InitializeStore()
    {
        // COSMETIC ITEMS - No gameplay advantage
        AddStoreItem(new StoreItem
        {
            Id = "hud_theme_neon",
            Name = "Neon HUD Theme",
            Description = "Futuristic blue neon HUD theme",
            Category = StoreCategory.Cosmetic,
            Price = 500,
            Currency = CurrencyType.Credits,
            Type = ItemType.Cosmetic
        });

        AddStoreItem(new StoreItem
        {
            Id = "kill_effect_lightning",
            Name = "Lightning Kill Effect",
            Description = "Electrifying effect when you eliminate an enemy",
            Category = StoreCategory.Cosmetic,
            Price = 300,
            Currency = CurrencyType.Credits,
            Type = ItemType.Effect
        });

        // CONVENIENCE ITEMS - Save time, not power
        AddStoreItem(new StoreItem
        {
            Id = "extra_race_slots",
            Name = "Additional Race Slots",
            Description = "Unlock 2 additional race slots (total 5 races)",
            Category = StoreCategory.Convenience,
            Price = 1000,
            Currency = CurrencyType.Credits,
            Type = ItemType.Permanent
        });

        AddStoreItem(new StoreItem
        {
            Id = "skill_reset_token",
            Name = "Skill Reset Token",
            Description = "Instantly reset all skill points for free redistribution",
            Category = StoreCategory.Convenience,
            Price = 100,
            Currency = CurrencyType.Credits,
            Type = ItemType.Consumable
        });

        // VIP PACKAGES - Quality of life improvements
        AddStoreItem(new StoreItem
        {
            Id = "vip_bronze_30d",
            Name = "Bronze VIP (30 Days)",
            Description = "10% XP bonus, priority queue, exclusive chat color",
            Category = StoreCategory.Vip,
            Price = 2500,
            Currency = CurrencyType.Credits,
            Type = ItemType.Subscription
        });

        AddStoreItem(new StoreItem
        {
            Id = "vip_silver_30d",
            Name = "Silver VIP (30 Days)",
            Description = "15% XP bonus, reserved slots, custom HUD themes",
            Category = StoreCategory.Vip,
            Price = 4000,
            Currency = CurrencyType.Credits,
            Type = ItemType.Subscription
        });

        AddStoreItem(new StoreItem
        {
            Id = "vip_gold_30d",
            Name = "Gold VIP (30 Days)",
            Description = "20% XP bonus, all cosmetics, exclusive events access",
            Category = StoreCategory.Vip,
            Price = 6000,
            Currency = CurrencyType.Credits,
            Type = ItemType.Subscription
        });

        Console.WriteLine($"[Monetization] Initialized {_storeItems.Count} store items");
    }

    private void AddStoreItem(StoreItem item)
    {
        _storeItems[item.Id] = item;
    }

    public async Task<PurchaseResult> PurchaseItemAsync(ulong playerId, string itemId)
    {
        if (!_storeItems.TryGetValue(itemId, out var item))
        {
            return new PurchaseResult { Success = false, Message = "Item not found" };
        }

        // Check if player already owns this item (for permanent items)
        if (item.Type == ItemType.Permanent && HasPlayerPurchased(playerId, itemId))
        {
            return new PurchaseResult { Success = false, Message = "You already own this item" };
        }

        // Check currency
        var playerCurrency = GetPlayerCurrency(playerId, item.Currency);
        if (playerCurrency < item.Price)
        {
            return new PurchaseResult
            {
                Success = false,
                Message = $"Insufficient {item.Currency}. Need {item.Price}, have {playerCurrency}"
            };
        }

        // Process purchase
        var purchase = new Purchase
        {
            Id = Guid.NewGuid().ToString(),
            PlayerId = playerId,
            ItemId = itemId,
            Price = item.Price,
            Currency = item.Currency,
            PurchaseDate = DateTime.UtcNow,
            ServerId = _serverId
        };

        // Deduct currency
        DeductPlayerCurrency(playerId, item.Currency, item.Price);

        // Add to player's purchases
        if (!_playerPurchases.ContainsKey(playerId))
        {
            _playerPurchases[playerId] = new List<Purchase>();
        }
        _playerPurchases[playerId].Add(purchase);

        // Apply item effects
        await ApplyItemEffectsAsync(playerId, item);

        // Save purchase
        if (_storage != null)
        {
            await _storage.LogPlayerEventAsync(playerId.ToString(), "item_purchased",
                JsonSerializer.Serialize(purchase));
        }

        // Publish event
        _eventBus.Publish(new ItemPurchasedEvent
        {
            PlayerId = playerId,
            ItemId = itemId,
            ItemName = item.Name,
            Price = item.Price,
            Currency = item.Currency
        });

        Console.WriteLine($"[Monetization] Player {playerId} purchased {item.Name} for {item.Price} {item.Currency}");

        return new PurchaseResult
        {
            Success = true,
            Message = $"Successfully purchased {item.Name}!",
            Purchase = purchase
        };
    }

    private async Task ApplyItemEffectsAsync(ulong playerId, StoreItem item)
    {
        switch (item.Type)
        {
            case ItemType.Subscription:
                await ApplyVipSubscriptionAsync(playerId, item);
                break;

            case ItemType.Consumable:
                await ApplyConsumableEffectsAsync(playerId, item);
                break;

            case ItemType.Permanent:
                await ApplyPermanentEffectsAsync(playerId, item);
                break;
        }
    }

    private async Task ApplyVipSubscriptionAsync(ulong playerId, StoreItem item)
    {
        var durationDays = item.Properties.GetValueOrDefault("duration_days", 30);
        var tier = item.Properties.GetValueOrDefault("vip_tier", "bronze").ToString();
        var xpMultiplier = Convert.ToSingle(item.Properties.GetValueOrDefault("xp_multiplier", 1.0f));

        var vipStatus = new VipStatus
        {
            PlayerId = playerId,
            Tier = tier!,
            StartDate = DateTime.UtcNow,
            EndDate = DateTime.UtcNow.AddDays(Convert.ToInt32(durationDays)),
            XpMultiplier = xpMultiplier,
            Benefits = ExtractVipBenefits(item)
        };

        _vipPlayers[playerId] = vipStatus;

        _eventBus.Publish(new VipStatusChangedEvent
        {
            PlayerId = playerId,
            NewTier = tier!,
            Duration = TimeSpan.FromDays(Convert.ToInt32(durationDays))
        });
    }

    private List<string> ExtractVipBenefits(StoreItem item)
    {
        var benefits = new List<string>();

        if (item.Properties.GetValueOrDefault("priority_queue", false).ToString() == "True")
            benefits.Add("priority_queue");

        if (item.Properties.GetValueOrDefault("reserved_slots", false).ToString() == "True")
            benefits.Add("reserved_slots");

        return benefits;
    }

    private async Task ApplyConsumableEffectsAsync(ulong playerId, StoreItem item)
    {
        Console.WriteLine($"[Monetization] Applied consumable effects for {item.Name}");
        // Implementation would apply consumable effects
    }

    private async Task ApplyPermanentEffectsAsync(ulong playerId, StoreItem item)
    {
        Console.WriteLine($"[Monetization] Applied permanent effects for {item.Name}");
        // Implementation would apply permanent effects
    }

    public void GrantCredits(ulong playerId, int amount, string reason = "")
    {
        _playerCredits.AddOrUpdate(playerId, amount, (k, v) => v + amount);

        _eventBus.Publish(new CreditsGrantedEvent
        {
            PlayerId = playerId,
            Amount = amount,
            Reason = reason,
            NewTotal = _playerCredits[playerId]
        });

        Console.WriteLine($"[Monetization] Granted {amount} credits to player {playerId}. Reason: {reason}");
    }

    public int GetPlayerCredits(ulong playerId)
    {
        return _playerCredits.GetValueOrDefault(playerId, 0);
    }

    private int GetPlayerCurrency(ulong playerId, CurrencyType currency)
    {
        return currency switch
        {
            CurrencyType.Credits => GetPlayerCredits(playerId),
            CurrencyType.PremiumTokens => GetPlayerPremiumTokens(playerId),
            _ => 0
        };
    }

    private void DeductPlayerCurrency(ulong playerId, CurrencyType currency, int amount)
    {
        switch (currency)
        {
            case CurrencyType.Credits:
                _playerCredits.AddOrUpdate(playerId, 0, (k, v) => Math.Max(0, v - amount));
                break;

            case CurrencyType.PremiumTokens:
                _playerPremiumTokens.AddOrUpdate(playerId, 0, (k, v) => Math.Max(0, v - amount));
                break;
        }
    }

    public bool HasPlayerPurchased(ulong playerId, string itemId)
    {
        return _playerPurchases.GetValueOrDefault(playerId, new List<Purchase>())
            .Any(p => p.ItemId == itemId);
    }

    public VipStatus? GetPlayerVipStatus(ulong playerId)
    {
        if (_vipPlayers.TryGetValue(playerId, out var vip) && vip.IsActive)
        {
            return vip;
        }
        return null;
    }

    public float GetVipXpMultiplier(ulong playerId)
    {
        var vip = GetPlayerVipStatus(playerId);
        return vip?.XpMultiplier ?? 1.0f;
    }

    public int GetPlayerPremiumTokens(ulong playerId)
    {
        return _playerPremiumTokens.GetValueOrDefault(playerId, 0);
    }

    public List<StoreItem> GetStoreItems(StoreCategory? category = null)
    {
        var items = _storeItems.Values.Where(item => item.IsAvailable);

        if (category.HasValue)
        {
            items = items.Where(item => item.Category == category.Value);
        }

        return items.OrderBy(item => item.Category)
                   .ThenBy(item => item.Price)
                   .ToList();
    }

    public async Task<DailyBonusResult> ClaimDailyBonusAsync(ulong playerId)
    {
        var baseBonus = _balance.GetInt("economy.daily_bonus_base", 100);
        GrantCredits(playerId, baseBonus, "Daily bonus");

        return new DailyBonusResult
        {
            Success = true,
            Message = $"Daily bonus claimed! +{baseBonus} credits",
            CreditsEarned = baseBonus,
            CurrentStreak = 1
        };
    }

    private void UpdateVipStatuses(object? state)
    {
        var currentTime = DateTime.UtcNow;
        var expiredVips = _vipPlayers.Values
            .Where(vip => currentTime >= vip.EndDate)
            .ToList();

        foreach (var expiredVip in expiredVips)
        {
            _vipPlayers.TryRemove(expiredVip.PlayerId, out _);
            Console.WriteLine($"[Monetization] VIP status expired for player {expiredVip.PlayerId}");
        }
    }

    public MonetizationStats GetMonetizationStats()
    {
        return new MonetizationStats
        {
            TotalPurchases = _playerPurchases.Values.SelectMany(p => p).Count(),
            ActiveVipPlayers = _vipPlayers.Count,
            TotalCreditsInCirculation = _playerCredits.Values.Sum(),
            TotalPremiumTokens = _playerPremiumTokens.Values.Sum(),
            Revenue = _playerPurchases.Values.SelectMany(p => p).Sum(p => p.Price * 0.01m)
        };
    }

    public void Dispose()
    {
        _vipUpdateTimer?.Dispose();
    }
}

// Supporting classes
public class StoreItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public StoreCategory Category { get; set; }
    public int Price { get; set; }
    public CurrencyType Currency { get; set; }
    public ItemType Type { get; set; }
    public bool IsAvailable { get; set; } = true;
    public Dictionary<string, object> Properties { get; set; } = new();
}

public class Purchase
{
    public string Id { get; set; } = "";
    public ulong PlayerId { get; set; }
    public string ItemId { get; set; } = "";
    public int Price { get; set; }
    public CurrencyType Currency { get; set; }
    public DateTime PurchaseDate { get; set; }
    public string ServerId { get; set; } = "";
}

public class VipStatus
{
    public ulong PlayerId { get; set; }
    public string Tier { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public float XpMultiplier { get; set; } = 1.0f;
    public List<string> Benefits { get; set; } = new();
    public bool IsActive => DateTime.UtcNow < EndDate;
}

public class PurchaseResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public Purchase? Purchase { get; set; }
}

public class DailyBonusResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int CreditsEarned { get; set; }
    public int CurrentStreak { get; set; }
}

public class MonetizationStats
{
    public int TotalPurchases { get; set; }
    public int ActiveVipPlayers { get; set; }
    public long TotalCreditsInCirculation { get; set; }
    public long TotalPremiumTokens { get; set; }
    public decimal Revenue { get; set; }
}

// Events
public class ItemPurchasedEvent
{
    public ulong PlayerId { get; set; }
    public string ItemId { get; set; } = "";
    public string ItemName { get; set; } = "";
    public int Price { get; set; }
    public CurrencyType Currency { get; set; }
}

public class VipStatusChangedEvent
{
    public ulong PlayerId { get; set; }
    public string NewTier { get; set; } = "";
    public TimeSpan Duration { get; set; }
}

public class CreditsGrantedEvent
{
    public ulong PlayerId { get; set; }
    public int Amount { get; set; }
    public string Reason { get; set; } = "";
    public int NewTotal { get; set; }
}

// Enums
public enum StoreCategory
{
    Cosmetic,
    Convenience,
    Vip,
    SeasonPass,
    Currency
}

public enum ItemType
{
    Cosmetic,
    Effect,
    Consumable,
    Permanent,
    Subscription,
    SeasonPass
}

public enum CurrencyType
{
    Credits,
    PremiumTokens
}
