using System.Collections.Generic;
using WcsEngine.Data;
using WcsEngine.Balance;
using WcsEngine.Core;

namespace WcsEngine.UI;

public class HudManager
{
    private readonly BalanceProvider _balance;
    private readonly EventBus _eventBus;
    private readonly Dictionary<ulong, bool> _hudVisibility = new();

    public HudManager(BalanceProvider balance, EventBus eventBus)
    {
        _balance = balance;
        _eventBus = eventBus;
    }

    public void RegisterPlayer(WcsPlayer player)
    {
        _hudVisibility[player.SteamId] = true;
    }

    public void UnregisterPlayer(ulong playerId)
    {
        _hudVisibility.Remove(playerId);
    }

    public void UpdateHud(WcsPlayer player)
    {
        // Simplified - just check visibility
        if (_hudVisibility.TryGetValue(player.SteamId, out var visible) && visible)
        {
            // In real implementation, this would send UI updates
        }
    }

    public void ShowNotification(ulong playerId, string title, string message, NotificationType type = NotificationType.Info, float duration = 3.0f)
    {
        _eventBus.Publish(new NotificationEvent
        {
            PlayerId = playerId,
            Title = title,
            Message = message,
            Type = type,
            Duration = duration
        });
    }

    public void ShowCombatText(ulong playerId, string text, CombatTextType type, float value = 0, string color = "#FFFFFF")
    {
        _eventBus.Publish(new CombatTextEvent
        {
            PlayerId = playerId,
            Text = text,
            Type = type,
            Value = value,
            Color = color
        });
    }

    public void SetHudVisibility(ulong playerId, bool visible)
    {
        _hudVisibility[playerId] = visible;
    }

    public Dictionary<string, object> GetHudStatistics()
    {
        return new Dictionary<string, object>
        {
            ["registered_players"] = _hudVisibility.Count,
            ["active_huds"] = _hudVisibility.Values.Count(v => v)
        };
    }
}

// UI Events
public class NotificationEvent
{
    public ulong PlayerId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public NotificationType Type { get; set; }
    public float Duration { get; set; }
}

public class CombatTextEvent
{
    public ulong PlayerId { get; set; }
    public string Text { get; set; } = "";
    public CombatTextType Type { get; set; }
    public float Value { get; set; }
    public string Color { get; set; } = "";
}

public enum NotificationType { Info, Success, Warning, Error, Achievement, LevelUp, Combat }
public enum CombatTextType { Damage, Healing, XpGain, CriticalHit }
