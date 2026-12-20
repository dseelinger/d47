## Model and effort

An issue's own size wins within the rules below (see **The size each issue names**); this table
sizes the issues that state none. Emit the exact tokens, so the line can be pasted: `opus` / `sonnet` / `haiku`,
`low` / `medium` / `high` / `xhigh` / `max`.

| Model | Effort | When |
| --- | --- | --- |
| `haiku` | `medium` | A generated table or a string. Almost never — the generators are the edit point, not the table. |
| `sonnet` | `medium` | The default. The issue names the cause and the fix follows from it. |
| `opus` | `medium` | The cause is named but the fix is a judgement: placement, layout, which of several sites changes. |
| `opus` | `high` | The fix crosses a project boundary, moves a Core seam, touches `TickLoop` or its subscribers, or the issue names a symptom without a cause. |

`opus medium` is for the one row where a single judgement sits among routine work. Do not pair
`sonnet` with `high`: work that needs more than `sonnet medium` goes to `opus`.

`low` only for a change whose diff you could write from the title. `xhigh` or `max` where the issue
is an architecture question filed as a bug — flag those as candidates for the `needs-architect` label
