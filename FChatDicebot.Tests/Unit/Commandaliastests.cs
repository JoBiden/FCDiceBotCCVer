using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>
    /// Guards the alias wiring. <see cref="ChatBotCommand.Aliases"/> is the single source of
    /// truth: the dispatcher resolves through it and !help prints from it, so an alias is added
    /// by putting one string in that array. These tests pin the three ways that can go wrong —
    /// an alias that doesn't route, an alias that shadows a real command, and two commands
    /// claiming the same alias — none of which has a visible symptom until a resident types it.
    /// </summary>
    [Collection("Database")]
    public class CommandAliasTests
    {
        private readonly BotCommandController _controller;

        // The fixture guarantees MonDB.Initialize has run before the reflection-based command
        // loader instantiates the database-backed commands.
        public CommandAliasTests(TestDatabaseFixture fixture)
        {
            _controller = new BotCommandController(null);
        }

        [Fact]
        public void EveryDeclaredAlias_ResolvesToTheCommandThatDeclaredIt()
        {
            var broken = new List<string>();

            foreach (ChatBotCommand cmd in _controller.BotCommands)
            {
                foreach (string alias in cmd.Aliases ?? new string[0])
                {
                    ChatBotCommand resolved = _controller.FindCommandByName(alias);
                    if (!ReferenceEquals(resolved, cmd))
                    {
                        broken.Add("!" + alias + " (declared on !" + cmd.Name + ") resolved to "
                            + (resolved == null ? "nothing" : "!" + resolved.Name));
                    }
                }
            }

            Assert.True(broken.Count == 0, "Aliases that don't dispatch: " + string.Join("; ", broken));
        }

        [Fact]
        public void NoAlias_ShadowsARealCommandName()
        {
            var names = new HashSet<string>(
                _controller.BotCommands.Where(c => !string.IsNullOrEmpty(c.Name)).Select(c => c.Name),
                StringComparer.OrdinalIgnoreCase);

            var shadowed = _controller.BotCommands
                .SelectMany(c => (c.Aliases ?? new string[0]).Select(a => new { Command = c, Alias = a }))
                .Where(x => names.Contains(x.Alias))
                .Select(x => "!" + x.Alias + " on !" + x.Command.Name)
                .ToList();

            // The dispatcher ignores such an alias rather than misrouting, but the resident is
            // still promised a shorthand in !help that lands on a different command.
            Assert.True(shadowed.Count == 0,
                "Aliases that collide with an existing command name: " + string.Join("; ", shadowed));
        }

        [Fact]
        public void NoAlias_IsClaimedByTwoCommands()
        {
            var duplicates = _controller.BotCommands
                .SelectMany(c => (c.Aliases ?? new string[0]).Select(a => new { Command = c, Alias = a }))
                .GroupBy(x => x.Alias, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Select(x => x.Command).Distinct().Count() > 1)
                .Select(g => "!" + g.Key + " claimed by " + string.Join(" and ", g.Select(x => "!" + x.Command.Name)))
                .ToList();

            Assert.True(duplicates.Count == 0, "Aliases claimed twice: " + string.Join("; ", duplicates));
        }

        [Theory]
        // The long-standing aliases, which used to each need a delegating command class.
        [InlineData("hug", "cuddle")]
        [InlineData("dress", "dressup")]
        [InlineData("hire", "employ")]
        [InlineData("profile", "dossier")]
        [InlineData("bio", "dossier")]
        [InlineData("balance", "bank")]
        [InlineData("money", "bank")]
        [InlineData("stats", "statistics")]
        [InlineData("commands", "help")]
        [InlineData("suggestion", "feedback")]
        [InlineData("whatis", "identifier")]
        [InlineData("list", "category")]
        [InlineData("identifiers", "category")]
        [InlineData("w", "work")]
        [InlineData("v", "volunteer")]
        [InlineData("c", "consent")]
        [InlineData("accept", "consent")]
        [InlineData("refuse", "no")]
        [InlineData("decline", "no")]
        [InlineData("o", "oops")]
        [InlineData("withdraw", "oops")]
        [InlineData("cancel", "oops")]
        [InlineData("gc", "gamecommand")]
        [InlineData("g", "gamecommand")]
        // The pair swapped round when the listing became cross-type: !collection is the command
        // and !bottles is the name residents already knew it by.
        [InlineData("bottles", "collection")]
        public void Alias_DispatchesToItsCanonicalCommand(string alias, string canonicalName)
        {
            ChatBotCommand resolved = _controller.FindCommandByName(alias);

            Assert.NotNull(resolved);
            Assert.Equal(canonicalName, resolved.Name);
        }

        [Fact]
        public void EveryCommandInTheHelpListing_Resolves()
        {
            // A name here that matches nothing prints as a plain "!whatever" with its alias
            // subtext silently missing — no error, just a quietly wrong listing.
            var unresolved = ChateauHelp.AllListedCommands(_controller)
                .Where(n => _controller.FindCommandByName(n) == null)
                .ToList();

            Assert.True(unresolved.Count == 0,
                "!help lists commands that don't exist: " + string.Join(", ", unresolved));
        }

        [Fact]
        public void EveryCategorisedCommand_LandsInAHelpSection()
        {
            // The listing is derived from Category, so the one way a command can still go missing
            // is a Category that ChateauHelp.SectionFor doesn't recognise — a typo, or a new
            // grouping invented in a command file without teaching the listing about it. Either
            // way the command silently vanishes from !help, which is exactly the failure the
            // hand-maintained arrays used to produce.
            var homeless = _controller.BotCommands
                .Where(c => !string.IsNullOrEmpty(c.Name) && !string.IsNullOrEmpty(c.Category))
                .Where(c => !c.HideFromHelpListing && !c.RequireBotAdmin && !c.RequireChannelAdmin)
                .Where(c => !string.Equals(c.Category, "Admin", StringComparison.OrdinalIgnoreCase))
                .Where(c => ChateauHelp.SectionFor(c) == null)
                .Select(c => "!" + c.Name + " (Category \"" + c.Category + "\")")
                .Distinct()
                .ToList();

            Assert.True(homeless.Count == 0,
                "Commands whose Category no !help section accepts: " + string.Join("; ", homeless));
        }

        [Theory]
        [InlineData("drinkfrom", ChateauHelp.HelpSection.Involved)]
        [InlineData("letdrink", ChateauHelp.HelpSection.Involved)]
        [InlineData("kiss", ChateauHelp.HelpSection.Casual)]
        [InlineData("breed", ChateauHelp.HelpSection.Commitment)]
        [InlineData("curse", ChateauHelp.HelpSection.Consequence)]
        [InlineData("detox", ChateauHelp.HelpSection.Recovery)]
        [InlineData("roll", ChateauHelp.HelpSection.Dicebot)]
        // The two untitled blocks split on RequireChannel, not on Category: !bank and !drink are
        // both "General", and only one of them can be used outside a channel.
        [InlineData("collection", ChateauHelp.HelpSection.General)]
        [InlineData("panties", ChateauHelp.HelpSection.Involved)]
        [InlineData("givepanties", ChateauHelp.HelpSection.Involved)]
        [InlineData("socks", ChateauHelp.HelpSection.Involved)]
        [InlineData("givesocks", ChateauHelp.HelpSection.Involved)]
        [InlineData("shoes", ChateauHelp.HelpSection.Involved)]
        [InlineData("giveshoes", ChateauHelp.HelpSection.Involved)]
        [InlineData("bra", ChateauHelp.HelpSection.Involved)]
        [InlineData("givebra", ChateauHelp.HelpSection.Involved)]
        [InlineData("hat", ChateauHelp.HelpSection.Involved)]
        [InlineData("givehat", ChateauHelp.HelpSection.Involved)]
        [InlineData("portrait", ChateauHelp.HelpSection.Involved)]
        [InlineData("giveportrait", ChateauHelp.HelpSection.Involved)]
        [InlineData("autograph", ChateauHelp.HelpSection.Involved)]
        [InlineData("giveautograph", ChateauHelp.HelpSection.Involved)]
        [InlineData("sign", ChateauHelp.HelpSection.Involved)]
        [InlineData("shedding", ChateauHelp.HelpSection.Involved)]
        [InlineData("giveshedding", ChateauHelp.HelpSection.Involved)]
        [InlineData("tissue", ChateauHelp.HelpSection.Involved)]
        [InlineData("givetissue", ChateauHelp.HelpSection.Involved)]
        [InlineData("bank", ChateauHelp.HelpSection.General)]
        [InlineData("statistics", ChateauHelp.HelpSection.General)]
        [InlineData("drink", ChateauHelp.HelpSection.Room)]
        [InlineData("consent", ChateauHelp.HelpSection.Room)]
        public void Command_IsListedInItsSection(string commandName, ChateauHelp.HelpSection expected)
        {
            Assert.Contains(commandName, ChateauHelp.ListedNames(_controller, expected));
        }

        [Fact]
        public void LegacyAndAdminCommands_StayOutOfTheListing()
        {
            var listed = new HashSet<string>(ChateauHelp.AllListedCommands(_controller),
                StringComparer.OrdinalIgnoreCase);

            // !setmark is superseded by !seteicon mark, the admin verbs are shown in their own
            // block and only to admins, and the unmigrated dicebot commands carry no Category.
            Assert.DoesNotContain("setmark", listed);
            Assert.DoesNotContain("namechange", listed);
            Assert.DoesNotContain("feedbacklist", listed);
            Assert.DoesNotContain("setidentifiereicon", listed);
            Assert.DoesNotContain("addchips", listed);
        }

        [Fact]
        public void EveryChateauAdminCommand_IsInTheAdminBlock()
        {
            // The admin block was the one part of the listing left hand-written after the rest
            // was derived, and it had already gone stale: !setidentifiereicon shipped and was
            // never added, so the place an admin looks to find it didn't mention it.
            var listed = new HashSet<string>(
                ChateauHelp.RestrictedListedNames(_controller, ChateauHelp.RestrictedBlock.BotAdmin),
                StringComparer.OrdinalIgnoreCase);

            var missing = _controller.BotCommands
                .Where(c => !string.IsNullOrEmpty(c.Name) && !string.IsNullOrEmpty(c.Category))
                .Where(c => c.RequireBotAdmin && !c.HideFromHelpListing)
                .Select(c => c.Name)
                .Where(n => !listed.Contains(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            Assert.True(missing.Count == 0,
                "Admin commands missing from the !help admin block: " + string.Join(", ", missing));
            Assert.Contains("namechange", listed, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("feedbacklist", listed, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("setidentifiereicon", listed, StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void LegacyDicebotAdminCommands_StayOutOfTheAdminBlock()
        {
            // Those carry no Category, which is what keeps them out of the Chateau readout —
            // the same rule that governs the general listing, applied to the admin one.
            var listed = new HashSet<string>(
                ChateauHelp.RestrictedListedNames(_controller, ChateauHelp.RestrictedBlock.BotAdmin),
                StringComparer.OrdinalIgnoreCase);

            Assert.DoesNotContain("addchipscode", listed);
            Assert.DoesNotContain("testops", listed);
        }

        [Fact]
        public void NoCommandAppearsInBothTheGeneralListingAndTheAdminBlock()
        {
            var listed = new HashSet<string>(ChateauHelp.AllListedCommands(_controller),
                StringComparer.OrdinalIgnoreCase);

            var leaked = ChateauHelp
                .RestrictedListedNames(_controller, ChateauHelp.RestrictedBlock.BotAdmin)
                .Where(n => listed.Contains(n))
                .ToList();

            Assert.True(leaked.Count == 0,
                "Admin commands shown to everyone: " + string.Join(", ", leaked));
        }

        [Theory]
        [InlineData("cuddle", "!cuddle [sub]!hug[/sub]")]
        [InlineData("bank", "!bank [sub]!balance, !money[/sub]")]
        [InlineData("kiss", "!kiss")]
        public void HelpListing_PrintsAliasesFromTheCommand(string commandName, string expected)
        {
            Assert.Equal(expected, ChateauHelp.ListEntry(_controller, commandName));
        }

        [Fact]
        public void InteractionAliases_AreAlsoRecognisedBySeteicon()
        {
            // !seteicon reaches the eicon map through the alias index rather than listing
            // aliases itself, so every alias of an interaction is accepted by construction.
            // This walks the live command set anyway: it's the guard that the seam still
            // resolves, which is what "!cum dispatches but !seteicon cum doesn't" looked like.
            var missing = new List<string>();

            foreach (ChatBotCommand cmd in _controller.BotCommands)
            {
                if (string.IsNullOrEmpty(cmd.Name)) continue;
                if (!InteractionEiconSupport.TryResolveTokenToVerbKeys(cmd.Name, out string[] commandKeys)) continue;

                foreach (string alias in cmd.Aliases ?? new string[0])
                {
                    if (!ChateauSeteicon.TryResolveTypedToken(_controller, alias, out string canonical, out string[] keys)
                        || canonical != cmd.Name
                        || !keys.SequenceEqual(commandKeys))
                    {
                        missing.Add("!" + alias + " (alias of the interaction !" + cmd.Name + ")");
                    }
                }
            }

            Assert.True(missing.Count == 0,
                "Interaction aliases !seteicon fails to resolve to their command: "
                + string.Join("; ", missing));
        }

        [Theory]
        [InlineData("hug", "cuddle")]
        [InlineData("cum", "climax")]
        [InlineData("cumfor", "climaxfor")]
        [InlineData("hire", "employ")]
        [InlineData("kiss", "kiss")]
        public void Seteicon_FoldsATypedTokenOntoItsCommandName(string typed, string expected)
        {
            Assert.True(ChateauSeteicon.TryResolveTypedToken(_controller, typed, out string canonical, out _));

            // The canonical name is what the confirmation says back, so !seteicon hug replies
            // about cuddling rather than echoing a name the rest of the feature doesn't use.
            Assert.Equal(expected, canonical);
        }

        [Theory]
        [InlineData("bank")]      // a real command, but not an interaction
        [InlineData("money")]     // ...nor is one of its aliases
        [InlineData("ass")]       // a bodypart: rejected here, resolved by the caller instead
        [InlineData("notacommand")]
        [InlineData("")]
        public void Seteicon_RejectsTokensThatArentInteractions(string typed)
        {
            Assert.False(ChateauSeteicon.TryResolveTypedToken(_controller, typed, out _, out _));
        }
    }
}
