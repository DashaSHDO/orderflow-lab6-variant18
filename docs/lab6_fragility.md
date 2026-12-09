# Lab 6 — variant 18 evidence

Student: Шкільнюк Дарія, group ДО-18В. Variant 18: B6, first-order promotion was applied to every order; O3, `CancelAsync` enumerated allowed statuses before restoring stock. The initial 1.5 source is captured by tag `lab6-as-received` at `2304c82`.

## Test runs

The final solution run used `ORDERFLOW_VARIANT=18` and passed 188 tests in six existing projects: Domain 140, Application 17, Smoke 6, Quote Suite A 6, Suite B 12, Suite C 7. See `reports/task4-final-tests.txt`. The B6 mutant was run separately and intentionally failed the later-order test: expected discount 149.70, actual 224.55 (`reports/task5-b6-mutant-red.txt`). With the fix, that same test passes (`reports/task4-b6-fixed.txt`).

## Double classification and rewrite

The original 17 application tests used Moq for the store and mail sender, and a fixed clock stub. Five verifications inspected store reads that were only arranged stubs. One test invoked a private method through reflection; another fixed a static suffix to assert a number; two draft-age tests mixed a stub clock with production code that read wall time; the invoice test mocked a virtual method on the SUT. `tests/OrderFlow.Application.Tests/Fakes.cs` replaces the store with a stateful fake, uses a mail spy and fixed clock. The final tests check order, invoice, stock, customer-visible mail, and promotion outcomes.

| Dependency | Boundary | Test double | What the assertion observes |
|---|---|---|---|
| `IOrderFlowStore` | managed persistence | `InMemoryStore` fake | orders, lines, stock, earlier orders |
| `IEmailSender` | external mail gateway | `SpyEmailSender` | recipient and message belongs to the order |
| `IClock` | system time | `FixedClock` stub | exact age boundary and event timestamp |
| `StockGate` | in-process coordination | real instance | no isolated interaction assertion |
| `PricingRules` | policy value | real instance | invoice/total result |
| `VariantOptions` | installation policy | real variant value | B6 configured explicitly in regression test |

## Fragility matrix

| Change | Original suite | Rewritten suite | Interpretation |
|---|---|---|---|
| R1 private helper renamed | fails at reflection lookup | remains green | false alarm from private member name |
| R2 store lookup order changed | sequence expectation fails | remains green | false alarm from collaborator order |
| R3 repeated item lookup optimized | exact call count fails | remains green | false alarm; merged quantity is unchanged |
| R4 promo helper bypasses virtual seam | wrong mock result | remains green and checks invoice outcome | false alarm from mocking the SUT |
| O3 status guard refactored to `status != Draft` | refactor only | remains green | same stock-restoration behavior for covered states |
| B6 promo applied on every order | setup can stub the rule and miss defect | fails: 224.55 instead of 149.70 | true regression; observable invoice discount changes |

The first-order B6 proof was run against the mutant and then the corrected implementation. The complete suite passes 188/188. The suffix is generated internally and the test checks its public two-digit format; no shared mutable static test hook remains. Expiry tests use a fixed clock at exactly 30 days and 30 days plus one second. The application test suite has no Moq, reflection or wall-clock references.

## Quality-pillar comparison

| Pillar | Original suite | Rewritten suite |
|---|---|---|
| Regression protection | brittle interactions can be green with a stubbed promotion result | invoice totals catch B6 and state assertions catch stock/order changes |
| Refactor tolerance | R1–R4 bind to private method, sequence, call count, and virtual seam | public outcomes remain stable through these changes |
| Fast feedback | 17 tests, sub-100 ms once warm | 17 tests, 17/17 in 126 ms in final full solution run |
| Maintainability | many mocks and per-call setups | one managed fake, one external spy, fixed time, business-readable arrangements |

## Reproduction commands

```powershell
$env:ORDERFLOW_VARIANT = "18"
dotnet test OrderFlow.slnx --configuration Release
dotnet test tests/OrderFlow.Application.Tests --filter "FullyQualifiedName~Paying_a_later_order"
```
