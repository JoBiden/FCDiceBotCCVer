using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// What someone typed about the items they want to hand over, for <c>!pay</c> (particular items, by
    /// SIN) and <c>!payinbulk</c> (an amount of one kind). They are separate commands so that a bare
    /// number has one meaning in each, and nobody hands over twelve bottles when they meant SIN 12.
    /// </summary>
    public class ItemRequest
    {
        public CollectionSection Section { get; private set; }

        /// <summary>The items named, or empty for an amount.</summary>
        public List<int> Serials { get; private set; } = new List<int>();

        /// <summary>How many change hands.</summary>
        public int Amount { get; private set; } = 1;

        /// <summary>Whether the other resident is being asked for theirs.</summary>
        public bool IsBill { get; private set; }

        /// <summary>Why the request can't be read, or null.</summary>
        public string Error { get; private set; }

        public const string NothingText = "We won't waste our time with empty transfers. Name at least one item!";

        /// <summary>
        /// Reads <c>!pay</c>'s terms. Every number is a SIN wherever it sits, since arguments come in any
        /// order, and a minus sign asks for the item instead. With no number at all, it is the newest one.
        /// </summary>
        public static ItemRequest ForParticularItems(string[] terms)
        {
            var request = new ItemRequest { Section = CollectiblePayment.SectionFor(terms) };
            foreach (string term in StoriedItem.NormalizeTerms(terms).Where(t => !string.IsNullOrEmpty(t)))
            {
                string digits = (term[0] == '#' ? term.Substring(1) : term).TrimEnd(',');
                if (!int.TryParse(digits, out int number)) continue;
                if (number == 0) return Failed(request.Section, NothingText);

                if (number < 0) request.IsBill = true;
                number = Math.Abs(number);
                if (!request.Serials.Contains(number)) request.Serials.Add(number);
            }

            request.Amount = Math.Max(1, request.Serials.Count);
            return request;
        }

        /// <summary>Reads <c>!payinbulk</c>'s terms: one amount, and never a SIN.</summary>
        public static ItemRequest ForAnAmount(string[] terms)
        {
            CollectionSection section = CollectiblePayment.SectionFor(terms);
            if (section == null)
            {
                return Failed(null, "Name a kind of item to hand over, such as bottles or panties. For currency, use !pay with any amount you like.");
            }
            if (StoriedItem.ParseNumbers(terms).Count > 0)
            {
                return Failed(section, "To hand over items by their SIN, use !pay. !payinbulk only takes an amount.");
            }

            int[] numbers = terms.Select(t => int.TryParse(t, out int n) ? (int?)n : null)
                .Where(n => n != null).Select(n => n.Value).ToArray();
            if (numbers.Length == 0)
            {
                return Failed(section, "How many? Name an amount, as in '3 " + section.FilterToken + "'.");
            }
            if (numbers[0] == 0) return Failed(section, NothingText);

            return new ItemRequest { Section = section, Amount = Math.Abs(numbers[0]), IsBill = numbers[0] < 0 };
        }

        private static ItemRequest Failed(CollectionSection section, string error)
        {
            return new ItemRequest { Section = section, Error = error };
        }
    }
}
