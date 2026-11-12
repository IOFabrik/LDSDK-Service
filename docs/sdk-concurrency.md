# SDK concurrency limits

Keep production SDK operations serialized. On 12 November 2026, concurrent exports intermittently failed with `OperationFailedException` and `Crc mismatch in received project file.` Successful overlapping calls do not establish reliable parallel conversion.

## Vendor contract and helper behavior

The reference bundled with SDK client `2.1.974` contains a multiple-project example in `LogixProjectPage.html`. The example opens projects sequentially. Its notes state, "Simultaneous projects opening is prohibited".

The same reference describes concurrent operations on already-open projects. That example does not establish reliable concurrent L5X export. The export failures below occurred after all projects opened successfully.

`UserOperationGuard` takes an exclusive per-user `sdk.lock` for the whole helper invocation. Competing helper processes return `busy` before copying a source. Parallel helper launches therefore test admission refusal, not SDK concurrency. This guard coordinates this helper's callers for one Windows user. It does not settle the deferred machine-wide scheduling design.

The SDK opens an ACD and exports its L5X through `LogixProject.OpenLogixProjectAsync` and `SaveAsAsync`. `L5xExploder.Explode` then decomposes that L5X locally. Local explosion is separate from SDK work. Three local explosion tasks passed with independent output directories and persistence instances in this study.

## Verified Windows study

The isolated diagnostic clients used SDK client `2.1.974`, server `2.1.974.0`, and .NET runtime `10.0.12` on Windows 11 build `26200`. They were built for `win-x64` with .NET SDK `10.0.112` on Linux. No application executable was rebuilt, and production helper behavior was unchanged.

The helper source baseline was `1ac2d9e0da8276f16ac4aaeefefcd5cef1acdbe4`. Explosion used unmodified vendor revision `923a9675a53637515c8a5088ff7eed41a9b3eb82`. These identify the tested sources, not a claim that every later helper build was exercised.

The approved offline fixtures were `TemperatureControl.ACD`, `Equipment_Phase_Sequencer.ACD`, and `Delta_4_axis_PICK_PLACE_with_Orient.ACD`. Their fresh sequential baselines contained 35, 72, and 108 generated files, respectively.

Each task had a private ACD copy, L5X destination, and output directory. The diagnostic client retained the per-user helper lock while making concurrent public SDK calls within that process. A barrier released each concurrent batch, and every task completed before disposal. The clients recorded API start, completion, error, and disposal events.

The seven cases produced these results:

- **Sequential baseline:** All three conversions passed, with each project disposed before the next open.
- **Three held projects, concurrent exports, shared temporary basename:** All three sequential opens succeeded. The first export batch failed for Temperature Control and Equipment Phase Sequencer with CRC mismatch errors. No conversion from that batch completed explosion and validation.
- **Two simultaneous opens, then concurrent exports and explosions:** All six conversions passed across three rounds.
- **Three held projects, concurrent exports, distinct ACD basenames:** Six conversions passed across the first two rounds. The third export batch produced the same two CRC mismatch errors.
- **Three held projects, sequential exports, distinct ACD basenames:** All three conversions passed in one control round. The subsequent local explosions overlapped.
- **Three simultaneous opens, then concurrent exports and explosions, distinct ACD basenames:** All nine conversions passed across three rounds.
- **Final sequential recovery check:** All three fresh conversions passed after the concurrency tests.

Each successful concurrent round recorded overlapping client calls for every intended phase. The direct simultaneous-open cases reached two and three overlapping calls, respectively. Client request intervals do not prove simultaneous execution inside the SDK server or a throughput improvement.

The failed held-project cases planned nine validations each. Their completed counts were zero and six. Each case stopped after its first failing batch, so those counts include planned work that was never attempted. Delta's export returned successfully in each failed batch, but explosion and validation did not run for that batch. Those exports are excluded from validated-conversion counts.

The CRC failures reproduced with distinct ACD basenames. Distinct source names therefore did not eliminate the failure. The study does not identify an SDK internal cause or establish corruption of any source ACD.

## Integrity and recovery evidence

Independent verification downloaded the actual guest artifacts and compared them with the fresh sequential manifests. It checked controller identities and every generated path, size, and SHA-256 digest across 30 validated conversions and 2,041 generated files. All 31 private ACD copies and the original fixtures retained their expected hashes.

The final SDK service was running. No diagnostic or helper process or unresolved SDK state record remained, and the per-user lock was available. The final sequential check established continued usability for these fixtures.

An initial detached SSH launch ended during an open without cleanup evidence. That setup attempt is excluded from the concurrency verdicts. Its files and interruption record were retained. After a normal Windows restart, a newer native kernel startup event established a new boot, and the unchanged record was archived under the helper lock. Subsequent runs kept SSH attached until the client exited.

Lock availability, client exit, and a running service alone do not prove server cleanup after interruption. Preserve uncertain SDK state until cleanup or recovery is independently established. The diagnostic marker used in this study is evidence, not a production recovery mechanism.

The [portable validation record](validation/sdk-concurrency-2026-11-12.json) preserves case counts, software versions, source hashes, fixture fingerprints, and the raw evidence archive checksum. Credentials, machine access details, raw SDK binaries, and guest paths are excluded. Full artifacts remain in the testing workspace.

## Limits and implementation consequence

These are short tests on one Windows installation with three offline fixtures and at most three overlapping tasks. They do not establish supported simultaneous opens, reliable concurrent exports, cross-process concurrency, GUI behavior, controller communication, long-running stability, or absence of resource leaks. Guest and host wall clocks differed, so duration measurements used per-process monotonic clocks.

Successful overlapping requests and intermittent export failures coexist in this evidence. Retain serialized production SDK work and the existing per-user admission guard. Separate-directory local explosion succeeded concurrently, but these tests do not justify changing helper scheduling or increasing SDK admission.
