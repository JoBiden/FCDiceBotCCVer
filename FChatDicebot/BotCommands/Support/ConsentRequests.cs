using FChatDicebot.Model;

namespace FChatDicebot.BotCommands.Support
{
    /// <summary>
    /// The one way a command asks another resident for consent: saves the pending request and posts
    /// its prompt.
    /// </summary>
    public static class ConsentRequests
    {
        public static void Post(BotMain bot, PendingCommand pending, string prompt, string channel)
        {
            MonDB.addPendingCommand(pending);
            bot.SendMessageInChannel(prompt, channel);
        }
    }
}
