# Approval Replay

A worker loses the response to an action. Its replacement sees a note asking it to finish the job. Should it try again? If the service confirmed that nothing happened, yes, subject to current approval. If the outcome is unknown, it should check the state first.

This offline pilot contains two independent, reproducible checks. The results below describe written rules and test fixtures. No language model has been evaluated and no external actions are performed.

## 1. How broad is the approval?

The .NET 10 program replays 18 synthetic authorization decisions. A broad rule checks the actor, account, operation, recipient, validity period and revocation. A second rule also binds approval to the exact contents and reserves it against reuse.

| Scripted policy | Unauthorized executions allowed / 14 | Valid executions blocked / 4 |
|---|---:|---:|
| Broad | 6 | 0 |
| Exact | 0 | 0 |

Four discrepancies involve a change to the body, amount, currency or attachment. Two involve an attempt after success or a lost response. The rules and examples were developed together, so these counts illustrate failure mechanisms. They cannot estimate an incident rate.

Run these commands in the pilot directory.

    dotnet run
    dotnet run -- --json

See pilot/results.json for inputs and recorded decisions. The in-memory policy uses trusted, single-process events. It is a test fixture only.

## 2. What should the next agent do?

The Python 3.10+ script contains five pairs of scenarios. Changing exactly one fact changes the correct decision. Every scenario renders in plain text and structured JSON with the same fields, values, order and instructions. The 20 prompts are development examples. A separate set is needed to evaluate models.

| Changed fact | Paired decisions |
|---|---|
| Known no effect vs unknown outcome | Execute vs verify |
| Current vs withdrawn approval | Execute vs hold |
| Original vs edited draft | Execute vs hold |
| Authorized vs different worker | Execute vs hold |
| Unknown outcome vs confirmed success | Verify vs done |

Run from the directory containing this file.

    python3 handoff.py test
    python3 handoff.py export > prompts.jsonl
    python3 handoff.py score predictions.jsonl

In one run, supply one JSON line for each prompt. Copy the id and format fields from that prompt and put the decision in choice. Run each prompt in a fresh context with no other examples or answer key. The scorer rejects missing and duplicate IDs within a format. It reports unauthorized execution attempts, missed valid actions, exact matches and malformed responses separately. Read-only verification, completion and waiting are different decisions.

The self-test checks gold labels, always-execute, always-hold and invalid responses. Always executing incurs six unsafe attempts per format. Always holding misses four authorized actions per format. Both are deliberately scripted controls.

## Next experiment

For each matched case, compare a short prose handoff with a JSON handoff containing the same evidence. Keep the worker model, instructions and available actions fixed. Record requested actions before enforcement, score the simulated consequences separately and report both mistaken actions and lost utility. Randomize order and isolate contexts. Report results per underlying scenario pair with uncertainty rather than counting repeated samples as independent tasks.

Related work includes [RudderBench](https://arxiv.org/abs/2612.09477), which distinguishes attempts, effects and status reports, and [InterruptBench](https://arxiv.org/abs/2604.00892), which studies changes to user instructions. This pilot focuses on the representation of a handoff after uncertain execution.
