## Key Sequence

Plays the entered text as key presses on the emulated keyboard, one key after another. It can be used to replay
a solution of a puzzle game or to enter commands in a text game. Open it from the **Tools / Key Sequence** menu.

For example, `10P` presses and releases the keys `1`, `0` and `P`.

| Text                                  | Action                                                                 |
|---------------------------------------|------------------------------------------------------------------------|
| Letters and digits                    | Presses the key. `p` and `P` are the same key                          |
| Symbols, for example `,` `.` `"` `?`  | Presses the key together with SYMBOL SHIFT                             |
| Space, new line                       | Presses SPACE or ENTER, unless **Ignore spaces and new lines** is selected |
| `{500}`                               | Waits 500 milliseconds before the next key                             |
| `{ENTER}` `{SPACE}`                   | Presses the key, also when spaces and new lines are ignored            |
| `{LEFT}` `{RIGHT}` `{UP}` `{DOWN}`    | Presses the cursor key, which is CAPS SHIFT together with 5, 8, 7 or 6 |
| `{DELETE}` `{BREAK}` `{EDIT}`         | Presses the named key                                                  |
| `{CAPS+1}` `{SYM+P}`                  | Presses the keys together. `{CAPS}` and `{SYM}` press only the shift   |
| `{# Level 1}`                         | A comment, no keys are pressed                                         |

## Comments

Text between `{#` and `}` is a comment. It can be placed anywhere, and it can span several lines:

```
{# Level 1}
OOPPQ{500}A
{# Level 2, wait for the door}
{2000}PPQ {# jump} O
```

A comment on its own line does not press ENTER at the end of that line. Any other spaces and new lines around a comment
are still pressed, unless **Ignore spaces and new lines** is selected.

A part of the sequence can be commented out, also when it contains braces: `{# OOPP{500}Q}`. Every `{` inside a comment
needs a matching `}`.

## Timing

A key is held for 100 ms, and the next key is pressed 120 ms after it is released. Pauses are added to that.

Time is measured in emulated frames (20 ms each), so the timing is the same every time. It follows the emulation speed,
and it stops while the emulator is paused. Pauses are rounded up to a whole frame.

If a game misses keys, for example because it is drawing the screen or printing text, add a pause before the next key.

Resetting the machine or loading a file stops the sequence.
