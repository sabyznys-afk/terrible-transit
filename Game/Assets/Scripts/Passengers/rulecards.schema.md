# Rule Card schema (D01 v1)
One text file may hold many cards. Lines are `key: value`; `#` starts a comment.

| key | meaning |
|---|---|
| `card` | starts a card; unique id |
| `archetype` | archetype id (F-055..F-067) |
| `want_key` / `peeve_key` / `quirk_key` | string-table keys (never display text, see L01) |
| `want` | condition `key op value`; ALL want conditions must hold |
| `peeve` | condition `key op value`; ANY peeve condition violates the card |
| `need` | `kind key op value` (D06); kind is `music`, `quiet`, `smooth` or `chat`. The need appears while the condition holds; `NeedSystem` says how each kind is met |

Operators: `<  <=  >  >=  ==  !=` (== and != use a 0.0001 tolerance). A world-state key that is missing (or NaN) never satisfies a condition, so a missing want fails and a missing peeve does not trigger. `Cards/archetypes.rulecards.txt` holds the 16 archetypes with PLACEHOLDER numbers.