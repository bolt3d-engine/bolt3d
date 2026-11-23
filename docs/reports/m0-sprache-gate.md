# M0 Sprache gate

- Package: Sprache 2.3.1 (latest stable on nuget.org, 2026-11-23), added to `Bolt.Blitz`.
- Runtime: .NET SDK 10.0.202, target net10.0, TreatWarningsAsErrors on.
- Scratch test (deleted afterwards): parser for `ident = number` returning a class implementing `IPositionAware<T>`, wrapped in `.Positioned()`.
  - Builds and runs on .NET 10: PASS.
  - Input `"\n\n    x = 1"` gives the parsed object line 3, column 5: PASS.
  - Failed parse (`TryParse("x = ")`) exposes `Remainder.Line` and `Remainder.Column` (1, > 1): PASS.
- Note: `.Positioned()` records the position where the wrapped parser starts, so leading whitespace must be consumed outside the positioned parser to get the position of the first token.
- Result: gate passed.
