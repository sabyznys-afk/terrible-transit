# Rule Card schema (D01 v1)
One text file may hold many cards. Lines are `key: value`; `#` starts a comment.

| key | meaning |
|---|---|
| `card` | starts a card; unique id |
| `archetype` | archetype id (F-055..F-067) |
| `want_key` / `peeve_key` / `quirk_key` | string-table keys (never display text, see L01) |
| `want` | condition `key op value`; ALL want conditions must hold |
| `peeve` | condition `key op value`; ANY peeve condition violates the card |

Operators: `<  <=  >  >=  ==  !=` (== and != use a 0.0001 tolerance). A world-state key that is missing (or NaN) never satisfies a condition, so a missing want fails and a missing peeve does not trigger. `Cards/archetypes.rulecards.txt` holds the 16 archetypes with PROVISIONAL numbers on `bus.speed` (m/s), `bus.lurch` (m/s^2) and `bus.noise` (0..100); `ArchetypeRuleCards.Create` gives the same cards at runtime.