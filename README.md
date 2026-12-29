# FCDiceBot

A C# / .NET Framework 4.8 chatbot for [F-List](https://www.f-list.net) chat (F-Chat). It has two halves:

- **Chateau Contract** — a consent-based social interaction system (interactions, currencies, titles, pledges, lasting effects) backed by MongoDB. Active development happens here.
- **Legacy dicebot** — dice rolling, card decks, casino chips, and channel games. Stable and rarely changed.

## Quick start

```
dotnet build FChatDicebot.sln
dotnet test FChatDicebot.Tests\FChatDicebot.Tests.csproj
```

The tests, and the bot itself, need MongoDB at `mongodb://localhost:27017`. To connect, the bot also needs `C:\BotData\DiceBot\account_settings.txt`, a JSON file in the shape of `FChatDicebot/SavedData/AccountSettings.cs`. Setup is covered step by step in [Installation and Setup](wiki-docs/Installation-and-Setup.md).

## Documentation

- [wiki-docs/Home.md](wiki-docs/Home.md) — landing page for everything below
- [Architecture](wiki-docs/Architecture.md) and [Development Guide](wiki-docs/Development-Guide.md) — how it is put together and how to extend it
- [Command Reference](wiki-docs/Command-Reference.md) — every command (in chat, `!help {command}` is authoritative)
- [Feature specs](wiki-docs/specs/README.md) — per-feature design and as-shipped notes
- [Documentation guide](wiki-docs/README.md) — read this before editing any doc
