using BBCodeParser.Tags;

namespace BBCodeParser.Nodes
{
    /// <summary>
    /// A closing token that ended no node: one with nothing of its name open to
    /// close, or one the grammar did not accept. It leaves no node, the text is
    /// printed as typed, and the tree reports it here.
    /// </summary>
    /// <remarks>
    /// DM3 addition against the original: the save path refuses such a token of a
    /// hiding tag (BBCODE_RENDERING.md, "Правило безопасного отказа"), and the tree
    /// is the one reading of the text it may ask.
    /// </remarks>
    public sealed class UnmatchedClosing
    {
        public UnmatchedClosing(Tag tag, int index, bool misspelled)
        {
            Tag = tag;
            Index = index;
            Misspelled = misspelled;
        }

        /// <summary>The tag the token names.</summary>
        public Tag Tag { get; }

        /// <summary>Where the token starts in the text the parser read.</summary>
        public int Index { get; }

        /// <summary>
        /// Whether the grammar did not accept it as a closing tag, such as
        /// <c>[/private="x"]</c>; otherwise it is well spelled and nothing of its
        /// name was open.
        /// </summary>
        public bool Misspelled { get; }
    }
}
