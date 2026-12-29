# F-List Integration

How FCDiceBot talks to F-List chat: signing in, the connection, incoming and outgoing messages, and rate limits. Everything here lives in `FChatDicebot/BotMain.cs` unless another file is named.

## Signing in

1. **Get a ticket.** `GetNewApiTicket()` clears the old ticket, asks `BotWebRequests.LoginToServerPublic` for a new one from F-List's `getApiTicket.php`, and waits for the answer. It gives up after about 100 seconds, and the bot doesn't connect.
2. **Connect** the WebSocket to `FListChatUri` (`wss://chat.f-list.net/chat2`).
3. **Identify.** `PerformStartupClientCommands()` sends `IDN` (built by `GetNewIDNRequest`: account, ticket, character, and the client name and version), then waits `InitialWaitTime` (5 seconds).
4. **Join channels and set status.** `JoinStartingChannels()` joins every saved channel marked `StartupChannel`, and the bot then sets itself online.

Account details come from `account_settings.txt`; see [Installation and Setup](Installation-and-Setup.md).

**Logs contain sign-in data.** The ticket is printed to the console and written to the log inside the `IDN` message. Treat the console output and the log folder as private.

## Wire format

Every message is a three-letter type followed by an optional JSON body, such as `MSG {"channel":"…","message":"…"}`. The body does not repeat the type. `Model/BotMessage.cs` prints outgoing messages in this form and also shortens text that is over the F-Chat limits (`MaximumCharsInMessageChannel`, `MaximumCharsInMessagePrivate`). Body shapes are the small `Model/*client.cs` (outgoing) and `Model/*server.cs` (incoming) classes.

## Incoming messages

The `switch` in `OnMessage` is authoritative.

| Type | What the bot does |
|------|-------------------|
| `MSG`, `PRI` | Hands the text to `InterpretChatCommand` |
| `PIN` | Queues a `PIN` reply, which keeps the connection alive |
| `JCH` | Greets the new arrival when the channel has `GreetNewUsers` on |
| `COL` | Channel op list: releases commands that were waiting on an op check, and caches the ops |
| `CDS` | Channel description: marks the channel as joined |
| `ERR` | Logged. Two codes are also used by `!auditchannels`: channel not found, and already in the channel |
| `NLN`, `FLN`, `STA`, `LIS`, `ICH`, `LCH`, `LRP`, `RLL` | Ignored |

Anything else is logged and otherwise ignored.

## Outgoing messages

Built by `BotMessageFactory` and added to a queue. The main entry points:

| Method | Sends |
|--------|-------|
| `SendMessageInChannel` | `MSG`, after applying the channel's display settings (number commas, currency name, spoilers) |
| `SendPrivateMessage` | `PRI` |
| `SendFutureMessage` | A message held back for a set number of milliseconds |
| `JoinChannel` / `LeaveChannel` | `JCH` / `LCH` |
| `SetStatus` | `STA` |
| `SetChannelDescription` | `CDS`, only where the channel allows it |
| `RequestChannelOpListAndQueueFurtherRequest` | `COL`, holding the command until the answer arrives |

## The run loop and rate limits

`RunLoopFList` ticks every `TickTimeMiliseconds` (200 ms) and sends at most one queued message per tick. `MSG` and `PRI` also wait for `MinimumTimeBetweenMessages` (1.5 seconds) since the last send, which is F-List's rule for bots: don't lower it. Other types go straight out.

The queue (`BotMessageQueue`) is first in, first out across every channel, so a burst in one channel delays replies in the others.

The same loop also updates running games, checks VelvetCuff orders every few seconds, sends delayed messages, runs the [random event](specs/Random-Events.md) scheduler, and closes group interactions whose consent window ran out.

## Reconnecting

When the socket is no longer alive, the bot waits `ReconnectTimeMs` (2 minutes), gets a fresh ticket, and repeats the sign-in steps. The wait is fixed and doesn't grow. If the socket closes with code 1015 (a TLS failure), it retries with TLS enabled explicitly.

## Channels and ops

- `ChannelsJoined` tracks where the bot is. A channel is added when its `CDS` arrives and removed by `LeaveChannel`.
- Commands with `RequireChannelAdmin` need the channel's op list. The bot uses the cached list if it is under an hour old (`ChannelOpsRefreshSeconds`); otherwise it asks F-List and holds the command until `COL` arrives.
- `!joinchannel` and `!leavethischannel` move the bot, `!setstartingchannel` marks a channel to join at startup, and `!auditchannels` checks saved channels against F-List.
- The command prefix is a per-channel setting (`CommandPrefix`). Private messages always use `!`.

## BBCode

F-Chat renders `[b]`, `[i]`, `[u]`, `[s]`, `[sub]`, `[sup]`, `[color=…]`, `[url=…]`, `[user]`, `[icon]`, `[eicon]`, `[session=…]`, `[channel]`, `[spoiler]` and `[noparse]`. How the bot uses them, including colors, is covered in the [Style Guide](Style-Guide.md); readouts go through `ReadoutText`.

## Discord

`RunLoopDiscord` and its connection code exist, but `Run()` no longer starts them. The `-discord` run mode therefore connects to nothing, and `-both` runs F-Chat only.

## Checking a connection

`!uptime` and `!botinfo` are the quickest test. Every command except `!joinchateau` needs a registered profile, so register the test character first. If the bot is silent, look at the console and the log folder described in [Installation and Setup](Installation-and-Setup.md#monitoring).

## See Also

- [Installation and Setup](Installation-and-Setup.md) - Initial configuration
- [Architecture](Architecture.md) - System design
- [Command Reference](Command-Reference.md) - Available commands
