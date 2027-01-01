using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>
    /// Every command appears in !help unless it opts out, and a new command can't reach a
    /// release without a section and a description.
    /// </summary>
    [Collection("Database")]
    public class HelpListingTests
    {
        /// <summary>
        /// The dicebot commands that predate the help fields. Entries come off as they are given
        /// a Category. Never add one: a new command sets Category, ShortDescription and Usage.
        /// </summary>
        private static readonly HashSet<string> LegacyWithoutHelp = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "addtogame", "auditchannels",
            "cardinfo", "deckinfo", "deckjson", "decklist", "deletecustomdeck",
            "deletejobslist", "deletepotion", "deletetable", "dicehelp", "directory", "discardcard",
            "discardfromplay", "drawcard", "droppotion", "endhand", "gamehelp",
            "gamesessions", "generatemonster", "generatepotion", "generatepotioninfo",
            "helpgame", "hidecard", "jobslistjson", "joinchannel", "leavethischannel",
            "luckforecast", "movecard", "mydecks", "mytables", "playcard", "playfromdiscard",
            "potionjson", "rachel",
            "removefromgame", "removeolddata", "resetdeck",
            "revealcard", "revealpotion", "savecustomdeck", "savecustomdecksimple", "savejobslist",
            "savepotion", "savetable", "savetablesimple", "sendallchannels", "sendtochannel",
            "setchanneldescription", "setstartingchannel", "setstatus", "showcardpiles", "showchannelsjoined",
            "showdecks", "showhand", "showmonster", "showpotion", "showpotionmenu",
            "showpotionprices", "showpotions", "showprofile", "showtables", "shuffledeck", "shufflediscardintodeck",
            "slots", "slotsinfo", "tableinfo", "tablejson", "takefromdiscard", "takefromplay",
            "testchannel", "testchar", "testdiscordemote", "testextractpotions", "testops", "testresetcooldowns",
            "testsethand", "testslotrolls", "testviewdeck", "timeout", "unlockdice",
            "unlockdiceall", "updatesetting", "updatesettingall", "usepower", "usepower2", "usepowersecondary",
            "viewsettings", "viewstartupchannels",
        };

        private readonly BotCommandController _controller;

        public HelpListingTests(TestDatabaseFixture fixture)
        {
            _controller = new BotCommandController(null);
        }

        private IEnumerable<ChatBotCommand> Named()
        {
            return _controller.BotCommands.Where(c => !string.IsNullOrEmpty(c.Name));
        }

        [Fact]
        public void EveryCommand_IsPrintedExactlyOnce_UnlessItOptsOut()
        {
            string listing = ChateauHelp.BuildListing(_controller)
                + ChateauHelp.BuildRestrictedListing(_controller, includeAdminCommands: true);
            // Aliases print in subtext; dropping them leaves one "!name" per command.
            string withoutAliases = Regex.Replace(listing, @"\[sub\].*?\[/sub\]", "");

            var wrong = Named()
                .Where(c => !c.HideFromHelpListing)
                .Select(c => c.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(n => n != "help" && n != "joinchateau")
                .Select(n => new { n, count = Regex.Matches(withoutAliases, "!" + Regex.Escape(n) + @"(?![a-z0-9])", RegexOptions.IgnoreCase).Count })
                .Where(x => x.count != 1)
                .Select(x => "!" + x.n + " printed " + x.count + " times")
                .ToList();

            Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        }

        [Fact]
        public void EveryCommand_DeclaresItsHelpFields_ExceptTheLegacyOnes()
        {
            var incomplete = Named()
                .Where(c => !LegacyWithoutHelp.Contains(c.Name))
                .Where(c => string.IsNullOrEmpty(c.Category)
                    || string.IsNullOrEmpty(c.ShortDescription)
                    || string.IsNullOrEmpty(c.Usage))
                .Select(c => "!" + c.Name)
                .Distinct()
                .ToList();

            Assert.True(incomplete.Count == 0,
                "Set Category, ShortDescription and Usage on: " + string.Join(", ", incomplete));
        }

        [Fact]
        public void LegacyList_HoldsOnlyCommandsThatStillNeedIt()
        {
            var uncategorised = new HashSet<string>(
                Named().Where(c => string.IsNullOrEmpty(c.Category)).Select(c => c.Name),
                StringComparer.OrdinalIgnoreCase);

            var stale = LegacyWithoutHelp.Where(n => !uncategorised.Contains(n)).ToList();

            Assert.True(stale.Count == 0, "Remove from LegacyWithoutHelp: " + string.Join(", ", stale));
        }

        [Fact]
        public void AdminCommands_AreOnlyPrintedForAdmins()
        {
            string listing = ChateauHelp.BuildListing(_controller)
                + ChateauHelp.BuildRestrictedListing(_controller, includeAdminCommands: false);

            var leaked = Named().Where(c => c.RequireBotAdmin)
                .Where(c => Regex.IsMatch(listing, "!" + Regex.Escape(c.Name) + @"(?![a-z0-9])", RegexOptions.IgnoreCase))
                .Select(c => "!" + c.Name)
                .ToList();

            Assert.True(leaked.Count == 0, "Shown to everyone: " + string.Join(", ", leaked));
        }

        [Fact]
        public void Discover_WorksInADirectMessage()
        {
            Assert.False(_controller.FindCommandByName("discover").RequireChannel);
            Assert.Contains("discover", ChateauHelp.ListedNames(_controller, ChateauHelp.HelpSection.General));
        }
    }
}
