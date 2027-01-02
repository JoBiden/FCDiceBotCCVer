using FChatDicebot.InteractionProcessors.Casual;
using FChatDicebot.InteractionProcessors.Commitment;
using FChatDicebot.InteractionProcessors.Consequence;
using FChatDicebot.InteractionProcessors.Involved;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.InteractionProcessors
{
    /// <summary>
    /// Registry that manages all interaction processors.
    /// Automatically discovers and registers all processor implementations.
    /// </summary>
    public class InteractionProcessorRegistry
    {
        private static Dictionary<string, IInteractionProcessor> _processors = new Dictionary<string, IInteractionProcessor>();
        private static bool _initialized = false;

        /// <summary>
        /// Initialize the registry by discovering all interaction processors.
        /// This is called automatically on first use.
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;

            //casual interactions
            RegisterProcessor(new KissProcessor());
            RegisterProcessor(new CuddleProcessor());
            RegisterProcessor(new HandholdProcessor());
            RegisterProcessor(new SpankProcessor());
            RegisterProcessor(new BullyProcessor());
            RegisterProcessor(new BoobhatProcessor());
            RegisterProcessor(new LickProcessor());
            RegisterProcessor(new PetProcessor());
            // LapsitProcessor backs both !lap and !sit — same instance under two type keys
            // so each verb routes to the shared give/take logic.
            var lapsit = new LapsitProcessor();
            RegisterProcessor(lapsit);
            RegisterProcessor(LapsitProcessor.SitType, lapsit);

            //commitment interactions
            RegisterProcessor(new MarkProcessor());
            RegisterProcessor(new EntitleProcessor());
            RegisterProcessor(new PetrifyProcessor());
            RegisterProcessor(new PlantProcessor());
            RegisterProcessor(new ObjectifyProcessor());
            RegisterProcessor(new ConsumeProcessor());
            RegisterProcessor(new EmployProcessor());
            RegisterProcessor(new BondProcessor());
            RegisterProcessor(new BreedProcessor());
            RegisterProcessor(new TrainProcessor());
            // Only the giving verb: a statuette can't be asked for, and !pledge reads these keys too.
            RegisterProcessor(StatuetteProcessor.GiveVerb, new StatuetteProcessor());
            // CorruptionProcessor backs both !corrupt and !purify — same instance under
            // two type keys so each verb routes to the shared sign-aware logic.
            var corruption = new CorruptionProcessor();
            RegisterProcessor(corruption);
            RegisterProcessor(CorruptionProcessor.PurifyType, corruption);

            //involved interactions
            RegisterProcessor(new FeedProcessor());
            RegisterProcessor(new GoldenProcessor());
            RegisterProcessor(new DressupProcessor());
            RegisterProcessor(new MilkProcessor());
            RegisterProcessor(new PaymentGiveProcessor());
            RegisterProcessor(new PaymentReceiveProcessor());
            // ClimaxforProcessor backs both !climaxfor and !climax — same instance under
            // two type keys; the typed verb decides who's credited as the climaxer.
            var climaxfor = new ClimaxforProcessor();
            RegisterProcessor(climaxfor);
            RegisterProcessor(ClimaxforProcessor.ClimaxType, climaxfor);
            // SourceDrinkProcessor backs both !drinkfrom and !letdrink — same instance under
            // two type keys; the typed verb decides which side drinks.
            var sourceDrink = new SourceDrinkProcessor();
            RegisterProcessor(sourceDrink);
            RegisterProcessor(SourceDrinkProcessor.LetDrinkType, sourceDrink);
            // One ClothingProcessor per article, each under its asking and offering verbs; the
            // typed verb decides which side ends up holding it.
            foreach (ClothingKind kind in ClothingKind.All)
            {
                var clothing = new ClothingProcessor(kind);
                RegisterProcessor(clothing);
                RegisterProcessor(kind.GiveVerb, clothing);
            }
            var portrait = new PortraitProcessor();
            RegisterProcessor(portrait);
            RegisterProcessor(PortraitProcessor.GiveVerb, portrait);
            var autograph = new AutographProcessor();
            RegisterProcessor(autograph);
            RegisterProcessor(AutographProcessor.GiveVerb, autograph);
            var shedding = new SheddingProcessor();
            RegisterProcessor(shedding);
            RegisterProcessor(SheddingProcessor.GiveVerb, shedding);
            var tissue = new TissueProcessor();
            RegisterProcessor(tissue);
            RegisterProcessor(TissueProcessor.GiveVerb, tissue);

            //consequence interactions
            RegisterProcessor(new MonsterizeProcessor());
            RegisterProcessor(new RenameProcessor());
            RegisterProcessor(new OdorizeProcessor());
            RegisterProcessor(new BreakProcessor());
            RegisterProcessor(new DoseProcessor());
            RegisterProcessor(new InfestProcessor());
            RegisterProcessor(new CurseProcessor());

            _initialized = true;
        }

        /// <summary>
        /// Register a processor under its own InteractionType key.
        /// </summary>
        private static void RegisterProcessor(IInteractionProcessor processor)
        {
            _processors[processor.InteractionType.ToLower()] = processor;
        }

        /// <summary>
        /// Register a processor under an additional alias type key. Used when one processor
        /// instance backs multiple interaction verbs (e.g. CorruptionProcessor handles both
        /// <c>"corrupt"</c> and <c>"purify"</c>).
        /// </summary>
        private static void RegisterProcessor(string interactionType, IInteractionProcessor processor)
        {
            _processors[interactionType.ToLower()] = processor;
        }

        /// <summary>
        /// Get the processor for a specific interaction type
        /// </summary>
        public static IInteractionProcessor GetProcessor(string interactionType)
        {
            Initialize(); // Ensure registry is initialized

            string key = interactionType.ToLower();
            if (_processors.ContainsKey(key))
            {
                return _processors[key];
            }

            return null;
        }

        /// <summary>
        /// Check if a processor exists for an interaction type
        /// </summary>
        public static bool HasProcessor(string interactionType)
        {
            Initialize();
            return _processors.ContainsKey(interactionType.ToLower());
        }

        /// <summary>
        /// Get all registered interaction types
        /// </summary>
        public static List<string> GetAllInteractionTypes()
        {
            Initialize();
            return _processors.Keys.ToList();
        }

        /// <summary>
        /// Get all processors for a specific investment level
        /// </summary>
        public static List<IInteractionProcessor> GetProcessorsByInvestmentLevel(string investmentLevel)
        {
            Initialize();
            return _processors.Values
                .Where(p => p.InvestmentLevel.Equals(investmentLevel, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
    }
}
