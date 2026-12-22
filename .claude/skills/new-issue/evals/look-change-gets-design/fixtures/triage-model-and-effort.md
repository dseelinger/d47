## Model and effort

An issue's own size wins within the rules below (see **The size each issue names**); this table
sizes the issues that state none. Emit the exact tokens, so the line can be pasted: `opus` / `sonnet` / `haiku`,
`low` / `medium` / `high` / `xhigh` / `max`.

| Model | Effort | When |
| --- | --- | --- |
| `haiku` | `medium` | A generated table or a string. Almost never — the generators are the edit point, not the table. |
| `sonnet` | `low` | A change outside `src/` whose diff you could write from the title. |
| `opus` | `medium` | The default. The cause is named, whether the fix follows from it or is a judgement. |
| `opus` | `high` | The fix crosses a project boundary, moves a Core seam, touches `TickLoop` or its subscribers, or the issue names a symptom without a cause. |

Size an issue `sonnet` only at `low`; one whose own line says `sonnet medium` keeps it. Do not pair
`sonnet` with `high`: work that needs more than `sonnet low` goes to `opus`.

`low` only for a change whose diff you could write from the title. `xhigh` or `max` where the issue
is an architecture question filed as a bug — flag those as candidates for the `needs-architect` label
instead of picking an effort for them.

Never go below `medium` on anything in `src/`. `TreatWarningsAsErrors` is on and there is no
`#pragma warning disable` in the tree, so a careless fix does not merely read badly, it fails to
build.
