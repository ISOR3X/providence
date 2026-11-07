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

What to watch for:

- **Handles registered** grows with every distinct text and is never released (one per keystroke while typing).
  Content-hash measuring should bring this to 0.
- **Callbacks** while typing are 3 per frame, one per measure mode for the changed cell. They should not go up.
- **Steady** frames pay for reconciling every record even though layout is skipped.
