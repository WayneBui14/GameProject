// Data/Databases/CardDatabase.cs
// Static read-only catalog cho toàn bộ CardDef — load 1 lần khi boot.

using System;
using System.Collections.Generic;
using System.IO;
using CardGame.Data.Definitions;
using CardGame.Data.Parsers;

namespace CardGame.Data.Databases
{
    public sealed class CardDatabase
    {
        private readonly Dictionary<string, CardDef> _cards = new(StringComparer.Ordinal);
        private readonly List<CardDef>               _all   = new();

        public bool IsLoaded { get; private set; }
        public int  Count    => _all.Count;

        public IReadOnlyDictionary<string, CardDef> Catalog => _cards;
        public IReadOnlyList<CardDef>               All     => _all;

        public void LoadFromJson(string json)
        {
            _cards.Clear();
            _all.Clear();

            var parsed = CardParser.Parse(json);
            foreach (var card in parsed)
            {
                if (string.IsNullOrEmpty(card.Id)) continue;
                _cards[card.Id] = card;
                _all.Add(card);
            }
            IsLoaded = true;
        }

        public void LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"Card database JSON not found: {filePath}", filePath);
            LoadFromJson(File.ReadAllText(filePath));
        }

        public CardDef GetCard(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            return _cards.TryGetValue(cardId, out var def) ? def : null;
        }

        public bool TryGetCard(string cardId, out CardDef def)
        {
            if (string.IsNullOrEmpty(cardId)) { def = null; return false; }
            return _cards.TryGetValue(cardId, out def);
        }
    }
}
