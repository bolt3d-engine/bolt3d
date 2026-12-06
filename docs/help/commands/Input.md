Shows a prompt at the text cursor in the window, lets the person type a line, and gives back what was typed when they press Enter.

## Parameters

- `prompt$`: the text shown before the place where typing starts. Leave it out for no prompt.

## Returns

The typed text as a string, without the Enter. It is an empty string if Enter was pressed at once. To use a number, convert the string with `Int` or `Float`.

## Things to know

- The program waits at this command until Enter is pressed.
- Typing, Backspace, Delete, Home, End and the left and right arrow keys edit the line. A held key repeats. There is no limit on the length of the line.
- Esc clears the line that was typed so far. It does not end the command.
- A block cursor blinks at the place where the next letter goes.
- The typed line stays on the window, and the cursor goes to the start of the next line.
- The prompt and the line are drawn at the text cursor in the current colour and font, like `Print`; `Origin` and `Viewport` have no effect. Closing the window ends the program.

## See also

- `Print`
- `Write`
- `Locate`
- `Cls`

## Example

```bb run
Graphics 640,480,0,2
Color 255,255,255
name$ = Input$("Your name: ")
Print "Hello, " + name$ + "!"
age = Int(Input$("Your age: "))
Print "In ten years you will be " + (age + 10) + "."
Print "Press a key."
WaitKey
```
