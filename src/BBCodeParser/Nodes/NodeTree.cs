// Vendored from https://github.com/quilin/BBCodeParser - MIT, see LICENSE in
// this directory for the original copyright. The sources are the state that
// package BBCodeParser 1.0.0 was built from: upstream commit
// c2ccefdf9d657e130186b60fc253821c7af4e168.

using System;
using System.Collections.Generic;
using System.Text;

namespace BBCodeParser.Nodes
{
    public class NodeTree : Node
    {
        private readonly Dictionary<string, string> securitySubstitutions;
        private readonly Dictionary<string, string> aliasSubstitutions;
        private readonly Dictionary<string, string> textSubstitutions;

        public NodeTree(
            Dictionary<string, string> securitySubstitutions,
            Dictionary<string, string> aliasSubstitutions,
            Dictionary<string, string> textSubstitutions = null
        )
        {
            this.securitySubstitutions = securitySubstitutions;
            this.aliasSubstitutions = aliasSubstitutions;
            this.textSubstitutions = textSubstitutions;
            ChildNodes = new List<Node>();
            ParentNode = null;
        }

        // DM3 addition against the original: what a check of the text asks the
        // tree beside its nodes.

        /// <summary>
        /// The text the nodes were read from: the input with the characters the
        /// parser removes before reading removed. Every index of the tree is an
        /// index into it.
        /// </summary>
        public string Source { get; internal set; } = string.Empty;

        /// <summary>The closing tokens that ended no node, in no particular order.</summary>
        public IReadOnlyList<UnmatchedClosing> UnmatchedClosings => unmatchedClosings;

        internal readonly List<UnmatchedClosing> unmatchedClosings = new List<UnmatchedClosing>();

        // DM3 change against the original: the filter is applied by a pass of its
        // own, not by the output, so the output decides nothing (TreeFilter).

        /// <summary>
        /// A copy of the tree with only what <paramref name="filter"/> shows, and
        /// each attribute value as <paramref name="filterAttributeValue"/> gives it.
        /// </summary>
        public NodeTree Filter(Func<Node, bool> filter, Func<Node, string, string> filterAttributeValue = null) =>
            TreeFilter.Apply(this, new NodeTree(securitySubstitutions, aliasSubstitutions, textSubstitutions),
                filter, filterAttributeValue);

        // DM3 change against the original: each entry point starts the one iterative walk of Node.Render.
        public string ToHtml()
        {
            return Render(this, EmitMode.Html, securitySubstitutions, aliasSubstitutions);
        }

        // DM3 change against the original: no HTML escaping and the text
        // substitutions, so a reader of plain text gets no entities to undo.
        public string ToText()
        {
            return Render(this, EmitMode.Text, null, textSubstitutions);
        }

        public string ToBb()
        {
            // Security substitutions stay off: this gives back the source as typed.
            return Render(this, EmitMode.Bb, null, null);
        }

        internal override void Emit(
            StringBuilder output,
            Stack<EmitStep> pending,
            EmitStep step,
            Dictionary<string, string> securitySubstitutions)
        {
            PushChildren(pending, step.Mode, step.AliasSubstitutions);
        }
    }
}
