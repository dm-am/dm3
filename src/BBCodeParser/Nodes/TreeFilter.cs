// DM3 addition to the vendored BBCodeParser: this file is new.

using System;
using System.Collections.Generic;

namespace BBCodeParser.Nodes
{
    /// <summary>
    /// The pass that applies a filter to a tree: a copy holding only what the
    /// filter shows, which the output renders as it stands.
    /// </summary>
    /// <remarks>
    /// What the filter erases leaves with the tags it empties (Visibility) and the
    /// lines it empties (ErasedLines), so no output asks who reads what and no
    /// output can draw an erased node. The parsed tree stays whole. The copy has no
    /// source, its nodes stand at no index of it. Iterative like Node.Render.
    /// </remarks>
    internal static class TreeFilter
    {
        internal static NodeTree Apply(
            NodeTree tree,
            NodeTree copy,
            Func<Node, bool> filter,
            Func<Node, string, string> filterAttributeValue)
        {
            var shows = Visibility.Of(filter);
            var pending = new Stack<(Node Original, Node Copy)>();
            pending.Push((tree, copy));

            while (pending.Count > 0)
            {
                var (original, parent) = pending.Pop();
                var children = original.Children;
                var shown = new bool[children.Count];
                for (var i = 0; i < children.Count; i++)
                {
                    shown[i] = shows(children[i]);
                }

                var trimmed = ErasedLines.Trim(original, shown);
                for (var i = 0; i < children.Count; i++)
                {
                    if (!shown[i])
                    {
                        continue;
                    }

                    if (children[i] is TagNode tag)
                    {
                        var attributeValue = filterAttributeValue == null
                            ? tag.AttributeValue
                            : filterAttributeValue(tag, tag.AttributeValue);
                        var tagCopy = new TagNode(tag, parent, attributeValue);
                        parent.AddChild(tagCopy);
                        pending.Push((tag, tagCopy));
                        continue;
                    }

                    if (trimmed == null || !trimmed.TryGetValue(i, out var text))
                    {
                        parent.AddChild(children[i]);
                    }
                    else if (text != null)
                    {
                        parent.AddChild(text);
                    }
                }
            }

            return copy;
        }
    }
}
