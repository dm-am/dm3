using System;
using System.Collections.Generic;
using System.Linq;
using BBCodeParser;
using BBCodeParser.Nodes;
using BBCodeParser.Tags;
using DM.Domain.Core.Content;

namespace DM.Infrastructure.Core.Parsing;

/// <inheritdoc />
/// <remarks>
/// Asks the tree the page is drawn from, so the save path refuses what the page
/// reads and nothing read a second way: an open block is a node its own closing
/// tag did not end, a nested one a node under another, a closing tag with nothing
/// to close a token the tree reports beside its nodes, and markup after a
/// [noparse] left open is a question of order, answered by where each token
/// stands. Every surface reads hiding markup by the same rule, so one parser
/// answers for all of them.
///
/// A text too deep for a tree is read by the text check of the same rule
/// (<see cref="PrivateBlockMarkup"/>): the save path refuses such a text anyway
/// where it checks the depth, and elsewhere it still has to be told why.
/// </remarks>
public sealed class HidingMarkupCheck : IHidingMarkupCheck
{
    private readonly IBbParserProvider _parserProvider;

    /// <inheritdoc cref="HidingMarkupCheck"/>
    public HidingMarkupCheck(IBbParserProvider parserProvider) => _parserProvider = parserProvider;

    /// <inheritdoc />
    public string? GamePostRefusal(string? source)
    {
        if (!MayHide(source)) return null;

        if (Read(source) is not { } reading)
        {
            return PrivateBlockMarkup.IsBalanced(source) ? null : PrivateBlockMarkup.DescribeBalanceRefusal(source);
        }

        return reading.FirstFault() is { } fault
            ? PrivateBlockMarkup.Describe(fault.Fault, reading.Source, fault.At)
            : null;
    }

    /// <inheritdoc />
    public string? SurfaceRefusal(string? source)
    {
        if (!MayHide(source)) return null;

        if (Read(source) is not { } reading)
        {
            return PrivateBlockMarkup.ContainsPrivateMarkup(source)
                ? PrivateBlockMarkup.DescribeSurfaceRefusal(source)
                : null;
        }

        return reading.FirstToken() is var at and >= 0
            ? PrivateBlockMarkup.Describe(HidingMarkupFault.OffItsSurface, reading.Source, at)
            : null;
    }

    // Hiding markup names its tag, and a text that never names it is not parsed. Asked
    // of the text the parser reads: a character it removes can join the name.
    private static bool MayHide(string? source) =>
        !string.IsNullOrEmpty(source) &&
        ParserInput.Of(source).Contains(PrivateBlockMarkup.TagName, StringComparison.OrdinalIgnoreCase);

    private Reading? Read(string? source)
    {
        try
        {
            return new Reading(_parserProvider.GetForSurface(BbSurface.GamePost).Parse(source!));
        }
        catch (BbParserException)
        {
            return null;
        }
    }

    /// <summary>The hiding markup of one tree, in the terms the rule asks about.</summary>
    private sealed class Reading
    {
        private readonly List<(TagNode Node, bool Nested)> _blocks = [];
        private readonly List<UnmatchedClosing> _unmatched;
        private readonly int _unclosedVerbatimAt = -1;

        internal Reading(NodeTree tree)
        {
            Source = tree.Source;
            _unmatched = tree.UnmatchedClosings.Where(closing => closing.Tag.Hides).ToList();

            // Iterative: a tree is as deep as the parser lets it be.
            var pending = new Stack<(Node Node, bool InsideBlock)>();
            pending.Push((tree, false));
            while (pending.Count > 0)
            {
                var (node, insideBlock) = pending.Pop();
                if (node is TagNode tag)
                {
                    if (tag.Tag.Hides)
                    {
                        _blocks.Add((tag, insideBlock));
                        insideBlock = true;
                    }
                    else if (tag.Tag is CodeTag && !tag.IsBroken && !tag.IsClosed &&
                             (_unclosedVerbatimAt < 0 || tag.OpeningIndex < _unclosedVerbatimAt))
                    {
                        _unclosedVerbatimAt = tag.OpeningIndex;
                    }
                }

                foreach (var child in node.Children)
                {
                    pending.Push((child, insideBlock));
                }
            }
        }

        internal string Source { get; }

        /// <summary>
        /// The first fault in the order of the text, a block left open last: it
        /// is only known at the end of the text.
        /// </summary>
        internal (HidingMarkupFault Fault, int At)? FirstFault()
        {
            (HidingMarkupFault Fault, int At)? first = null;

            void Consider(HidingMarkupFault fault, int at)
            {
                if (first is not { } known || at < known.At) first = (fault, at);
            }

            // At one opening the order of the checks decides: the [noparse] above,
            // the spelling, the block around.
            foreach (var (node, nested) in _blocks)
            {
                if (_unclosedVerbatimAt >= 0 && node.OpeningIndex > _unclosedVerbatimAt)
                    Consider(HidingMarkupFault.AfterUnclosedVerbatim, node.OpeningIndex);
                else if (node.IsBroken)
                    Consider(HidingMarkupFault.Misspelled, node.OpeningIndex);
                else if (nested)
                    Consider(HidingMarkupFault.Nested, node.OpeningIndex);

                if (_unclosedVerbatimAt >= 0 && node.IsClosed && node.ClosingIndex > _unclosedVerbatimAt)
                    Consider(HidingMarkupFault.AfterUnclosedVerbatim, node.ClosingIndex);
            }

            foreach (var closing in _unmatched.Where(closing => !closing.Misspelled))
            {
                Consider(_unclosedVerbatimAt >= 0 && closing.Index > _unclosedVerbatimAt
                    ? HidingMarkupFault.AfterUnclosedVerbatim
                    : HidingMarkupFault.ClosesNothing, closing.Index);
            }

            if (first is not null) return first;

            // With no block inside another, at most one is open: it runs to the end.
            var open = _blocks.Select(block => block.Node).FirstOrDefault(node => !node.IsClosed);
            if (open is null) return null;

            // The closing tag spelled wrong inside it is the one the author meant.
            var misspelled = _unmatched
                .Where(closing => closing.Misspelled && closing.Index > open.OpeningIndex)
                .Select(closing => closing.Index)
                .DefaultIfEmpty(-1)
                .Min();
            return misspelled >= 0
                ? (HidingMarkupFault.MisspelledClosing, misspelled)
                : (HidingMarkupFault.Unclosed, open.OpeningIndex);
        }

        /// <summary>Where the first token of hiding markup stands, or -1.</summary>
        internal int FirstToken() =>
            _blocks.Select(block => block.Node.OpeningIndex)
                .Concat(_unmatched.Select(closing => closing.Index))
                .DefaultIfEmpty(-1)
                .Min();
    }
}
