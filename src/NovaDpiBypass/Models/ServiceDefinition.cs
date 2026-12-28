namespace NovaDpiBypass.Models;

public sealed record ServiceDefinition(
    string Id,
    string Name,
    string TestUrl,
    IReadOnlyList<string> Domains);

public static class ServiceCatalog
{
    public static readonly IReadOnlyList<ServiceDefinition> All =
    [
        new("youtube", "YouTube", "https://www.youtube.com/generate_204",
            ["youtube.com", "youtu.be", "googlevideo.com", "ytimg.com", "youtubei.googleapis.com", "youtube.googleapis.com"]),
        new("telegram", "Telegram", "https://telegram.org/",
            ["telegram.org", "t.me", "telegra.ph", "telegram.me", "telegram.dog"]),
        new("discord", "Discord", "https://discord.com/api/v9/gateway",
            ["discord.com", "discord.gg", "discord.media", "discordapp.com", "discordapp.net", "discordcdn.com"]),
        new("google", "Google", "https://www.google.com/generate_204",
            ["google.com", "googleapis.com", "gstatic.com"]),
        new("whatsapp", "WhatsApp", "https://web.whatsapp.com/",
            ["whatsapp.com", "whatsapp.net"]),
        new("tiktok", "TikTok", "https://www.tiktok.com/",
            ["tiktok.com", "tiktokcdn.com", "tiktokv.com"]),
        new("roblox", "Roblox", "https://www.roblox.com/",
            ["roblox.com", "rbxcdn.com"]),
        new("steam", "Steam", "https://store.steampowered.com/",
            ["steampowered.com", "steamcommunity.com", "steamstatic.com"])
    ];
}
