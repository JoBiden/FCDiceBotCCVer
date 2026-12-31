using FChatDicebot.Model;
using MongoDB.Bson;
using System;
using System.Collections.Generic;

namespace FChatDicebot.Database
{
    /// <summary>
    /// Interface for Chateau database operations.
    /// Allows for dependency injection and testing with mock databases.
    /// </summary>
    public interface IChateauDatabase
    {
        // Profile Operations
        string RegisterUserChateau(string userName);
        Profile GetProfile(string userName);
        List<Profile> GetAllProfiles();
        void SetProfile(string userName, Profile newProfile);
        void IncrementCount(string userName, string countLabel);
        void DecrementCount(string userName, string countLabel);
        void ChangeCount(string userName, string countLabel, int changeAmount);
        bool IncrementCountWithRateLimit(string userName, string countLabel, TimeSpan rateLimitDuration);
        bool ChangeCountByWithRateLimit(string userName, string countLabel, int changeAmount, TimeSpan rateLimitDuration);
        bool IsCountRateLimited(string userName, string countLabel);
        void SetCharacteristic(string userName, string characteristicLabel, string characteristicValue);
        void AddToList(string userName, string listLabel, string listValue);
        void RemoveFromList(string userName, string listLabel, string listValue);
        void SetTimer(string userName, string timerLabel, CoolDown timer);

        /// <summary>
        /// Replace a profile's collectibles, re-fetching the document immediately before
        /// writing (same narrow-window pattern as <see cref="SetTimer"/>) rather than reusing a
        /// profile snapshot the caller loaded earlier in its own command flow. Keeps !drink/!milk
        /// from reverting any currency/count/timer change that landed concurrently since the
        /// caller's own GetProfile.
        /// </summary>
        void SetCollectibles(string userName, List<Collectible> collectibles);

        /// <summary>
        /// Atomically reserve a block of <paramref name="count"/> consecutive collectible serial
        /// numbers and return the first one. A milking that produces three bottles makes one
        /// call and takes the returned value, +1, +2. Serials are globally unique across every
        /// collectible type and never reused, so two simultaneous acquisitions can never collide
        /// on a number.
        /// </summary>
        int ClaimCollectibleSerials(int count);

        /// <summary>
        /// How many profiles still carry the pre-collectibles <c>milkInventory</c> field. Zero on
        /// a migrated (or fresh) database. Exists only for the startup guard in
        /// <see cref="CollectiblesMigrationCheck"/> — an unmigrated profile loads silently with an
        /// empty collection rather than failing, so something has to go looking.
        /// </summary>
        int CountLegacyMilkInventoryProfiles();

        void ChangeCurrency(string userName, string currencyLabel, int changeAmount);

        /// <summary>
        /// Atomically remove <paramref name="amount"/> (a positive magnitude) of a currency from
        /// a profile. Unless <paramref name="allowNegative"/> is true, the debit only applies
        /// when the balance is &gt;= amount, so a concurrent/stale caller can never drive a normal
        /// currency below zero. Returns true iff the debit was applied.
        /// </summary>
        bool TryDebitCurrency(string userName, string currencyLabel, int amount, bool allowNegative);

        void ChangeEscrow(string userName, string escrowLabel, int changeAmount);
        void ChangeJobExperience(string userName, string jobLabel, int changeAmount);

        // Profile Query Operations (optimized queries that don't fetch entire profile)
        string GetDisplayName(string userName);

        /// <summary>
        /// Every registered resident's names, and nothing else. Backs bare-name targeting,
        /// which needs the whole roster on the command hot path — GetAllProfiles would
        /// deserialize every full profile document to answer the same question.
        /// </summary>
        List<ProfileName> GetProfileNames();

        Dictionary<string, int> GetCurrencies(string userName);
        string GetCharacteristic(string userName, string characteristic);

        // Interaction Operations
        void AddInteraction(Interaction toAdd);
        Interaction GetInteraction(ObjectId interactionId);
        void SetInteraction(Interaction editedInteraction);
        List<Interaction> GetInteractionsByInitiator(string initiator);
        List<Interaction> GetInteractionsByRecipient(string recipient);
        List<Interaction> GetInteractionsByType(string type);
        int CountInteractionsByInitiatorAndType(string initiator, string type);
        int CountInteractionsByRecipientAndType(string recipient, string type);
        int CountInteractionsBetweenUsersAndType(string user1, string user2, string type);
        long GetTypeCount(string profileName, string identifierType, string initiatorRecipientOrBoth);

        // Pending Command Operations
        void AddPendingCommand(PendingCommand toAdd);
        void UpdatePendingCommand(PendingCommand updated);
        PendingCommand GetPendingCommand(ObjectId commandId);
        PendingCommand GetPendingCommandAwaitingConsent(string awaitingConsentFrom);
        List<PendingCommand> GetPendingCommands(string awaitingConsentFrom);
        List<PendingCommand> GetPendingCommandsByGroupId(string groupId);
        List<PendingCommand> GetAllGroupPendingCommands();
        List<PendingCommand> GetPendingCommandsByInitiator(string initiator);
        void DeletePendingCommand(ObjectId commandId);

        // Duty Operations
        Duty GetDuty(string dutyLabel);
        void SetDuty(string label, Duty newDuty);
        List<Duty> GetDutiesByJob(string job);
        List<Duty> GetDutiesByCategory(string category);
        void AddPendingDuty(PendingDuty toAdd);
        PendingDuty GetPendingDuty(string awaitingInputFrom);
        void SetPendingDuty(PendingDuty updatedDuty);
        void DeletePendingDuty(ObjectId dutyId);

        // Random Event Operations (read-only in-bot; seeded externally like Duties)
        /// <summary>The Chateau's own characters: every profile marked <see cref="Profile.isNpc"/>.</summary>
        List<Profile> GetNpcs();

        List<RandomEvent> GetRandomEvents();
        List<RandomEvent> GetRandomEventsByCategory(string category);

        // Command Operations
        Command GetCommand(string commandName);
        List<Command> GetAllCommands();

        // Identifier Operations
        /// <summary>
        /// Look an identifier up by name alone. Identifier names are only unique WITHIN a
        /// category — "bimbo" is both an attire and a curse — so when two documents share a
        /// name this returns whichever one Mongo finds first. Use it only where the caller
        /// genuinely has no category in mind (<c>!whatis</c>, the eicon setters, the
        /// <c>Utils.*ToText</c> display fallbacks); anything that means "the X named N" must
        /// use the category-scoped overload instead.
        /// </summary>
        Identifier GetIdentifier(string type);
        /// <summary>
        /// Look an identifier up by name within a single category, and return null when no
        /// identifier of that name carries that category. This is the correct lookup for any
        /// caller that already knows which kind of identifier it wants: it is collision-proof
        /// (a colliding name in another category can never be returned) and it subsumes the
        /// "fetch by name, then verify categories.Contains(...)" check that callers used to
        /// write by hand — a check that silently failed when the name-only fetch returned the
        /// wrong document.
        /// </summary>
        Identifier GetIdentifier(string type, string category);
        List<Identifier> GetIdentifiersByCategory(string category);
        List<Identifier> GetAllIdentifiers();
        /// <summary>
        /// Set (or clear, with a null/empty eicon) an identifier's bot-wide decorative eicon.
        /// Returns false when no identifier of that type exists. Deliberately narrow: identifiers
        /// are otherwise curated directly in the database, and this is the one cosmetic field
        /// with an in-chat setter (<c>!setidentifiereicon</c>).
        /// </summary>
        bool SetIdentifierEicon(string type, string eicon);

        // Monster Stats Operations (global aggregate counts for breed/birth)
        MonsterStats GetMonsterStats(string key);
        List<MonsterStats> GetAllMonsterStats();
        void IncrementMonsterStats(string key, int pregnancyDelta, int offspringDelta);

        // Slots jackpot persistence, keyed per machine. Amounts maps currency -> running total;
        // an unset machine (or unset currency within it) returns/starts empty.
        Dictionary<string, int> GetSlotsJackpotAmounts(string machineKey);
        void SetSlotsJackpotAmounts(string machineKey, Dictionary<string, int> amounts);

        // Mod Message Operations
        string GetModMessage(string messageLabel);

        // Pledge Operations
        void AddPledge(Pledge pledge);
        Pledge GetPledge(ObjectId pledgeId);
        List<Pledge> GetPledgesByPledger(string pledger);
        List<Pledge> GetPledgesByPledgee(string pledgee);
        List<Pledge> GetAllPledges();
        List<Pledge> GetActivePledges(string pledger, string pledgee, string interactionType);
        void UpdatePledge(Pledge pledge);
        void DeletePledge(ObjectId pledgeId);

        // Birth Record Operations (append-only history; see Model.BirthRecord)
        /// <summary>
        /// Store one completed birth. Returns the id the record was stored under, so the
        /// caller can stamp it into the carrier's offspring log line.
        /// </summary>
        ObjectId AddBirthRecord(BirthRecord record);
        /// <summary>
        /// Every birth ever recorded, newest first. Unpaged on purpose: births are rare
        /// (a handful across the Chateau's whole history) and every caller wants the set,
        /// not a window into it.
        /// </summary>
        List<BirthRecord> GetAllBirthRecords();

        // Feedback Operations
        void AddFeedback(FeedbackEntry entry);
        List<FeedbackEntry> GetRecentFeedback(int count);

        // Database Management
        void ClearDatabase();
        void ClearCollection(string collectionName);
    }
}