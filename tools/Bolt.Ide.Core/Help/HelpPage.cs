namespace Bolt.Ide.Core;

public enum HelpTargetKind { Page, Example, External, Missing }

/// <param name="Value">Page: the page id; Example: the full path; External: the address; Missing: the raw target.</param>
public sealed record HelpTarget(HelpTargetKind Kind, string Value);

/// <param name="Signature">A command's signature as the editor shows it; else null.</param>
public sealed record HelpPage(string Id, string Title, string? Signature, IReadOnlyList<Block> Blocks);

public sealed record HelpSearchHit(string Title, string PageId);
