namespace NovaDpiBypass.Models;

public sealed record ServiceDefinition(
    string Id,
    string Name,
    IReadOnlyList<string> Domains);

public static class ServiceCatalog
{
    public static readonly IReadOnlyList<ServiceDefinition> All =
    [
        new("youtube", "YouTube",
            ["youtube.com", "youtu.be", "googlevideo.com", "ytimg.com", "youtubei.googleapis.com", "youtube.googleapis.com"]),
        new("telegram", "Telegram",
            ["telegram.org", "t.me", "telegra.ph", "telegram.me", "telegram.dog", "web.telegram.org"]),
        new("discord", "Discord",
            ["discord.com", "discord.gg", "discord.media", "discordapp.com", "discordapp.net", "discordcdn.com"]),
        new("google", "Google",
            ["google.com", "googleapis.com", "gstatic.com"]),
        new("whatsapp", "WhatsApp",
            ["whatsapp.com", "whatsapp.net"]),
        new("tiktok", "TikTok",
            ["tiktok.com", "tiktokcdn.com", "tiktokv.com"]),
        new("roblox", "Roblox",
            ["roblox.com", "rbxcdn.com"]),
        new("steam", "Steam",
            ["steampowered.com", "steamcommunity.com", "steamstatic.com"])
    ];
}
