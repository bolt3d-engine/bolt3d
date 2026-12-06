namespace Bolt.Ide.Core;

public enum HelpTargetKind { Page, Example, External, Missing }

/// <param name="Value">Page: the page id; Example: the full path; External: the address; Missing: the raw target.</param>
public sealed record HelpTarget(HelpTargetKind Kind, string Value);

/// <summary>Where a command comes from, for the mark beside its page's title; None for a page that is not a command's.</summary>
public enum HelpOrigin { None, Blitz3D, Bolt }

/// <param name="Signature">A command's signature as the editor shows it; else null.</param>
/// <param name="Category">A command's category in the catalog, for the line above the title; else null.</param>
/// <param name="Origin">A command's origin; else None.</param>
public sealed record HelpPage(string Id, string Title, string? Signature, IReadOnlyList<Block> Blocks, string? Category = null,
    HelpOrigin Origin = HelpOrigin.None);

public sealed record HelpSearchHit(string Title, string PageId);
