namespace MegaCrit.Sts2.Core.Models
{
    public sealed class CardModel(string name)
    {
        public override string ToString() => name;
    }
}

namespace MegaCrit.Sts2.Core.CardSelection
{
    // Mirrors the game's constructor rules for RequireManualConfirmation.
    public struct CardSelectorPrefs
    {
        public int MinSelect { get; }
        public int MaxSelect { get; }
        public bool RequireManualConfirmation { get; init; }

        public CardSelectorPrefs(int count) : this(count, count) { }

        public CardSelectorPrefs(int minCount, int maxCount)
        {
            MinSelect = minCount;
            MaxSelect = maxCount;
            RequireManualConfirmation = minCount >= 0 && minCount != maxCount;
        }
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Combat
{
    using MegaCrit.Sts2.Core.CardSelection;
    using MegaCrit.Sts2.Core.Models;

    public sealed class NPlayerHand
    {
        private readonly List<CardModel> _selectedCards = new();
        private CardSelectorPrefs _prefs;
        private TaskCompletionSource<IEnumerable<CardModel>>? _selectionCompletionSource;

        public Task<IEnumerable<CardModel>> BeginSelection(CardSelectorPrefs prefs)
        {
            _selectedCards.Clear();
            _prefs = prefs;
            _selectionCompletionSource = new TaskCompletionSource<IEnumerable<CardModel>>();
            return _selectionCompletionSource.Task;
        }

        public void ClickSimple(CardModel card) => SelectCardInSimpleMode(card);
        public void ClickUpgrade(CardModel card) => SelectCardInUpgradeMode(card);

        private void SelectCardInSimpleMode(CardModel card)
        {
            if (_selectedCards.Count >= _prefs.MaxSelect)
            {
                _selectedCards.RemoveAt(_selectedCards.Count - 1);
            }
            _selectedCards.Add(card);
        }

        private void SelectCardInUpgradeMode(CardModel card)
        {
            _selectedCards.Clear();
            _selectedCards.Add(card);
        }
    }
}
