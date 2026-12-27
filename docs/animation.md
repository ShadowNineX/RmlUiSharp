# Animating elements

`RmlElement.Animate` starts a native RmlUi animation of an RCSS property. Give it a target in RCSS syntax and a positive `TimeSpan`. It returns false when RmlUi cannot parse or animate the property. The optional `start` value overrides the current style. Starting another animation of the same property replaces the previous one.

```csharp
element.Animate("opacity", "1", TimeSpan.FromSeconds(1),
    curve: RmlTweenCurve.Quadratic, direction: RmlTweenDirection.InOut,
    iterations: 2, alternate: true, delay: TimeSpan.FromMilliseconds(200), start: "0");
element.AddAnimationKey("opacity", "0.5", TimeSpan.FromSeconds(1));
```

`AddAnimationKey` extends an existing animation and returns false if there is none. Iterations must be positive, or `-1` for indefinite repetition. A negative delay requests a start time in the past. Call `context.Update()` regularly. RmlUi uses the system interface's elapsed clock and limits how much animation time advances in one update. RmlUi evaluates the built-in curves in the native engine.

## Choosing an easing function

Use `RmlTween` to combine different incoming and outgoing curves or supply your own function. The same tween works with `Animate`, `AddAnimationKey` and standalone evaluation.

```csharp
var ease = new RmlTween(RmlTweenCurve.Quadratic, RmlTweenCurve.Cubic);
float quarter = ease.Evaluate(0.25f); // 0.125
element.Animate("opacity", "1", TimeSpan.FromSeconds(1), ease, start: "0");
element.AddAnimationKey("opacity", "0", TimeSpan.FromSeconds(1), ease.Reverse());

var smooth = new RmlTween(static t => t * t * (3 - 2 * t));
element.Animate("width", "20em", TimeSpan.FromMilliseconds(250), smooth);
```

`Reverse()` returns a new value with the incoming and outgoing curves swapped. `ToString()` returns the RmlUi name, for example `quadratic-in-cubic-out`. `Evaluate` accepts finite progress from zero to one and works without a UI session. An easing result can overshoot that range. `new RmlTween()` uses the native default of linear-out. `default(RmlTween)` has no curves and returns its input unchanged.

RmlUi stores a function pointer for each custom easing callback. The session keeps each distinct animation delegate alive until you dispose the UI. Reuse a static function or a stored delegate across animations. Avoid capturing long-lived object graphs and creating a fresh closure on every frame. Return a finite number and keep the callback independent of the UI. Exceptions are reported to the calling managed code when the native operation returns.
