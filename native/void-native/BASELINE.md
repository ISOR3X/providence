# Baseline

Measured before the bookkeeping refactors (content-hash measuring, removal in C#, one node table, style codegen).
Re-run after each step and compare:

```
cargo test --release baseline -- --ignored --nocapture --test-threads=1
```

The benchmark is `src/tests/bench.rs`. It times only the native `frame` call on table-shaped scenes (a column of rows,
each a row of measured text cells); filling the records in C# and drawing are not included.

Callbacks and handle counts are deterministic. Timings vary by up to about 2x between runs on the same machine, so
compare them over several runs and trust callbacks and handles first.

| scenario | nodes | us/frame | callbacks/frame | handles registered |
|---|---|---|---|---|
| cold first frame | 181 | 450-1100 | 450 (whole frame) | |
| steady (unchanged) | 181 | 2-4 | 0 | |
| resize back and forth | 181 | 75-130 | 0 | |
| typing in one cell | 181 | 19-28 | 3 | 300 over 300 frames |
| scroll one row per frame | 181 | 220-290 | 15 | 1500 over 300 frames |
| cold first frame | 2701 | 6000-7600 | 7200 (whole frame) | |
| steady (unchanged) | 2701 | 35-50 | 0 | |
| resize back and forth | 2701 | 1080-1270 | 0 | |
| typing in one cell | 2701 | 230-430 | 3 | 300 over 300 frames |
| scroll one row per frame | 2701 | 3200-3600 | 24 | 2400 over 300 frames |

Rows x columns: 181 nodes is 30 x 5, 2701 nodes is 300 x 8.

## After step 1 (content-hash measuring, ABI 4)

Measure handles no longer exist: nodes carry a hash of their content, and the cache is bounded (content unused for
1024 layout passes is dropped, checked every 256). The benchmark now reports cache entries instead of handles.

- Callbacks per frame are unchanged in every scenario (0 / 3 / 15 / 24 and 450 / 7200 on the cold frame).
- Timings are within the run-to-run noise, except scrolling the 2701-node scene, which measured 3200-3600 us before
  and about 4200 us after. Worth another look after the next steps; the cause is probably the hash lookup on every
  measure request that used to be a vector index.
- Nothing is registered or released any more, so the 300 handles per 300 keystrokes (and 1500 / 2400 while
  scrolling) are gone. The cache itself still grows by 300 entries over 300 frames of typing here, because 300 frames
  is far below the eviction horizon; `unused_content_is_dropped_from_the_cache` covers that it stays bounded.
- The C# side now hashes the text (FNV-1a) when a node's content changes. This is not covered by this benchmark.

## After step 2 (removal in C#, ABI 5)

C# frees the keys a build did not ask for (`NodeKeys.Sweep`), so `void_take_removed` and `removed_count` are gone and
the native side only drops unseen nodes. The benchmark has no removal scenario and none of its numbers moved beyond
the noise (callbacks unchanged; scrolling the 2701-node scene 3900 us). The C# sweep costs one integer comparison
per build when nothing was removed, and a pass over the keys otherwise; this is not covered by the benchmark.

What to watch for:

- **Handles registered** (baseline only) grew with every distinct text and was never released.
- **Callbacks** while typing are 3 per frame, one per measure mode for the changed cell. They should not go up.
- **Steady** frames pay for reconciling every record even though layout is skipped.
