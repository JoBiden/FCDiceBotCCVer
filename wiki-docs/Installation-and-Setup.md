# Installation and Setup

This guide will walk you through setting up FCDiceBot from scratch.

## Prerequisites

### Software Requirements

1. **.NET Framework 4.8 developer pack + dotnet CLI** (Visual Studio optional)
   - `dotnet build FChatDicebot.sln` builds everything; the test project is SDK-style
   - If using Visual Studio, don't add files via Solution Explorer — the main csproj globs `**\*.cs` and the IDE can expand the wildcard back into explicit entries

2. **MongoDB** (for database)
   - Download from [mongodb.com](https://www.mongodb.com/try/download/community)
   - Install and run MongoDB service
   - Default connection: `mongodb://localhost:27017`

3. **F-List Account**
   - Create account at [f-list.net](https://www.f-list.net)
   - Create a character for the bot to use

### Libraries (Included via NuGet)

- Newtonsoft.Json (13.0.3)
- websocket-sharp
- MongoDB.Driver (2.20.0)
- MongoDB.Bson (2.20.0)
- DnsClient (1.7.0)

## Installation Steps

### 1. Clone the Repository

```bash
git clone https://github.com/JoBiden/FCDiceBotCCVer.git
cd FCDiceBotCCVer
```

### 2. Build

```
dotnet build FChatDicebot.sln
```

(The solution file is `FChatDicebot.sln` at the repository root. NuGet packages are committed under `packages\`.)

### 3. Set Up Directory Structure

The bot expects data files in a specific location:

```
C:\BotData\
└── DiceBot\
    ├── account_settings.txt (required)
    ├── channel_settings.txt (created automatically)
    ├── logs\
    ├── ImmediateBackup\ (created automatically)
    └── [other data files created automatically]
```

Create this directory structure:

```cmd
mkdir C:\BotData\DiceBot
mkdir C:\BotData\DiceBot\ImmediateBackup
```

### 4. Configure Account Settings

Create `C:\BotData\DiceBot\account_settings.txt` with your F-List credentials:

The file is JSON of `SavedData/AccountSettings.cs` — that class is the authoritative field list. The core fields:

```json
{
  "AccountName": "your_flist_account",
  "AccountPassword": "your_password",
  "CharacterName": "BotCharacterName",
  "CName": "FCDiceBot",
  "AdminCharacters": ["YourMainCharacter", "AnotherAdminCharacter"]
}
```

Optional fields cover the other integrations: `DiscordBotToken`, `VcAccountName` / `VcAccountPassword` (VelvetCuff), `TrustedCharacters`, `AllowedChessEiconChannels`, `FullCosmeticsUnlockCharacters`, `MonsterGeneratorPresharedKey`.

**Security Note:** Keep this file secure. It contains your F-List password.

### 5. Configure MongoDB

#### Option A: Local MongoDB (Recommended for Development)

1. Install MongoDB Community Edition
2. Start MongoDB service:
   ```cmd
   net start MongoDB
   ```
3. Verify MongoDB is running:
   ```cmd
   mongosh --eval "db.version()"
   ```

The bot will automatically create the `ChateauDb` database and collections on first run.

#### Option B: Remote MongoDB

If using a remote MongoDB instance, update the connection string passed to `MonDB.Initialize(...)` in `BotMain.Run()` (`FChatDicebot/BotMain.cs`) — it defaults to `mongodb://localhost:27017` with database `ChateauDb`.

### 6. Channel Settings

Nothing to create by hand. The bot writes `C:\BotData\DiceBot\channel_settings.txt` itself, adding default settings for each channel as it meets it. Change them from chat, as a channel op:

```
!viewsettings
!updatesetting
```

The file is a JSON list of `SavedData/ChannelSettings.cs`, which is the full field list. The ones you are most likely to want are the command prefix, the toggles for chips, games, tables and slots, starting chips, new-user greetings, and `AllowRandomEvents`.

## Running the Bot

### Development Mode (Visual Studio)

1. Open the solution in Visual Studio
2. Set `FChatDicebot` as the startup project
3. Press F5 to run in debug mode

The bot will:
1. Load account settings
2. Backup existing data files
3. Connect to MongoDB (`MonDB.Initialize`)
4. Get F-List authentication ticket
5. Connect to WebSocket
6. Join starting channels (saved channel settings with `StartupChannel` set)
7. Set status to online

### Production Mode (Compiled)

1. Build in Release mode
2. Copy the compiled executable and dependencies
3. Ensure the bot can access:
   - `C:\BotData\DiceBot\`
   - MongoDB instance
   - Internet connection for F-List

Run the executable:

```cmd
FChatDicebot.exe
```

Run modes: `-flist` (default) and `-none` (starts without connecting to any chat server — useful for debugging startup). `-discord` and `-both` are still parsed, but the Discord loop is switched off in `BotMain.Run`, so they add nothing. Debug builds ignore the arguments.

## Initial Configuration

### 1. Test the Connection

Once running, the bot should:
- Connect to F-List
- Join configured channels
- Respond to commands

Test with a simple command:
```
!roll 1d20
```

### 2. Register

Two separate registrations exist:

```
!register      ← legacy dicebot: creates your per-channel chip pile (grants starting chips if enabled)
!joinchateau   ← Chateau Contract: creates your profile in the Chateau database
```

### 3. Add Admin Characters

Admin characters are defined in `account_settings.txt`. They can:
- Access bot admin commands
- Manage channel settings
- Clear data
- Create coupons

### 4. Configure Channels

Join the bot to channels with the admin command `!joinchannel adh-channelid` (or invite the bot character in F-List). Mark a channel to auto-join on startup with `!setstartingchannel`; review with `!viewstartupchannels`.

## Troubleshooting

### Bot Won't Connect to F-List

**Signing in fails** (the log says "Timeout on acquiring new API ticket")
- **Solution:** Check account credentials in `account_settings.txt`
- **Solution:** Ensure character exists and is owned by the account
- **Solution:** Check internet connection

**The WebSocket connection fails or drops** (the bot retries by itself every 2 minutes)
- **Solution:** Check F-List server status
- **Solution:** Check firewall settings

### Database Connection Issues

**The bot stops at startup or commands fail with a database error**
- **Solution:** Ensure MongoDB service is running
- **Solution:** Check connection string
- **Solution:** Verify MongoDB port (default: 27017)

### File Access Issues

**Account settings not found** (the console says "LoadAccountSettings file does not exist.")
- **Solution:** Create the file at `C:\BotData\DiceBot\account_settings.txt`
- **Solution:** Check file path matches expected location

**No permission to write to the data folder**
- **Solution:** Run as administrator (for initial setup)
- **Solution:** Grant write permissions to the directory

### Bot Not Responding to Commands

**Issue:** Bot joins but ignores commands
- **Check:** Command prefix (default: `!`)
- **Check:** User is registered (`!joinchateau` for Chateau commands, `!register` for chips)
- **Check:** Console for error messages

### Rate Limiting Issues

**Issue:** Commands timeout or are slow
- **Cause:** F-List enforces 1.5 second rate limit
- **Expected:** Bot will queue messages and send them gradually
- **Solution:** This is normal behavior, not an error

## Advanced Configuration

### Timing constants

`BotMain.cs` holds the timing knobs: `MinimumTimeBetweenMessages` (1500ms — don't lower it, F-List may ban), `TickTimeMiliseconds` (200ms run loop), `ReconnectTimeMs` (2 minutes). Channel-level knobs (slots cooldown, starting chips, random-event opt-in, …) are per-channel settings managed with `!updatesetting` / `!viewsettings`.

### VelvetCuff Integration (Optional)

For real currency chip purchases, add the VelvetCuff account credentials to `account_settings.txt`:

```json
{
  "AccountName": "...",
  "VcAccountName": "your_vc_account",
  "VcAccountPassword": "your_vc_password"
}
```

The connection logic lives in `VelvetcuffConnection.cs`.

## Maintenance

### Backups

The bot automatically backs up data files on startup to:
```
C:\BotData\DiceBot\ImmediateBackup\
```

For MongoDB backups:

```bash
mongodump --db ChateauDb --out C:\Backups\MongoDB\
```

### Updating the Bot

1. Pull latest changes:
   ```bash
   git pull origin main
   ```

2. Rebuild: `dotnet build FChatDicebot.sln`

3. Test (`dotnet test FChatDicebot.Tests\FChatDicebot.Tests.csproj`, needs local MongoDB) before deploying

4. Backup data before updating production

### Monitoring

Check logs for errors:
- Console output (if running in terminal)
- Log files in `C:\BotData\DiceBot\logs`
- MongoDB connection status
- F-List connection status

### Common Maintenance Tasks

**Clear chip balances:**
```
!removeallpiles
```
(Requires bot admin; see also `!removepile`, `!removeallchipsoveramount`)

**Clear pending interactions:**
- They expire after 10 minutes. They are stored in MongoDB, so restarting the bot doesn't clear them.

**Reset channel deck:**
```
!resetdeck
```

## Security Considerations

1. **Protect account_settings.txt and the logs folder** - The first holds the F-List password, and the logs include sign-in tickets
2. **Secure MongoDB** - Use authentication in production
3. **Admin access** - Only trusted characters in AdminCharacters list
4. **Rate limiting** - Prevents spam, protects against abuse

## Next Steps

- Read the [Command Reference](Command-Reference) to learn available commands
- Explore the [Interaction System](Interaction-System) for Chateau features
- Check the [Development Guide](Development-Guide) to add custom features
- Review the [Architecture](Architecture) to understand the system

## Getting Help

- Check console output for error messages
- Review MongoDB logs
- Verify F-List server status
- Check the wiki for your specific issue
