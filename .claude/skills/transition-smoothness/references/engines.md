# Instant-change patterns per engine

Grep these in the game's own code (skip engine, vendor, generated, `library/`, `temp/`, `Library/`,
`node_modules/`). Every hit is a candidate for SKILL.md step 2; most are fine (setup, end of a tween).

## Cocos Creator 3.x (TypeScript)

| Instant change | Grep | Eased alternative |
|---|---|---|
| show / hide | `\.active\s*=` , `node\.active` | `UIOpacity` 0 -> 255 with `tween(opacity).to(t, { opacity })`, set `active = false` in `.call()` after the fade |
| remove | `\.destroy\(\)`, `removeFromParent`, `removeAllChildren` | fade / scale out first, destroy in `.call()` |
| create / add | `addChild`, `instantiate(`, `new Node(` | start at opacity 0 or scale 0, tween in |
| opacity jump | `opacity\s*=\s*(0|255)` | tween the `UIOpacity` |
| sprite / colour swap | `spriteFrame\s*=`, `\.color\s*=` | cross-fade two sprites, or tween a colour proxy in `onUpdate` |
| text swap | `\.string\s*=` | scale-out / swap in `.call()` / pop back (backOut) |
| position / scale snap | `setPosition(`, `setScale(`, `\.position\s*=` in event handlers (not `update`) | `tween(node).to(t, { position }, { easing })` |
| scene cut | `director.loadScene`, `preloadScene` | fade a full-screen cover in, load, fade it out |
| tween kill | `Tween.stopAllByTarget`, `.stop()` | then tween on from the current value |
| particles | `ParticleSystem2D` `resetSystem`, `destroy` on an emitter | `stopSystem()` and destroy after the longest particle life |
| audio | `play()` / `stop()` on `AudioSource` with music | ramp `volume` |

Tween API: `tween(target).to(dur, props, { easing: 'sineOut' | 'quadIn' | 'cubicInOut' | 'backOut' ... , onUpdate }).delay().call().union().repeatForever().start()`.
Gotchas: tweens of an inactive node do not run (3.8); `UIOpacity` does not fade `Graphics` fills
(fade a sprite instead); Widget re-alignment can snap positions on resize. Browser run:
`build/web-mobile/index.html`, or the playable-ads-adapter single HTML. Scene graph from the page:
`cc.director.getScene()`, screen position with `canvas.cameraComponent.worldToScreen()`;
`getComponent('cc.UITransform')` (string names; `cc.UITransform` may not be on `window.cc`).

## Cocos Creator 2.x (JS / TS)

Same as above with `cc.tween(node).to(t, { opacity: 0 })` (opacity is on the node), `node.active`,
`node.destroy()`, `cc.director.loadScene`, `runAction(cc.fadeOut(...))` for old code. `cc.Sprite.spriteFrame =`,
`cc.Label.string =`.

## Unity (C#)

| Instant change | Grep | Eased alternative |
|---|---|---|
| show / hide | `SetActive\(`, `\.enabled\s*=`, `CanvasGroup.alpha\s*=\s*[01]` | `CanvasGroup` alpha tween (DOTween `DOFade`, LeanTween `alphaCanvas`, or a coroutine with `Mathf.SmoothStep`), `SetActive(false)` on complete |
| remove / spawn | `Destroy\(`, `Instantiate\(` | scale / fade in after `Instantiate`; fade out then `Destroy(go, delay)` |
| sprite / colour / text | `\.sprite\s*=`, `\.color\s*=`, `\.text\s*=`, `SetText\(` | cross-fade (two Images), `DOColor`, punch-scale on text change |
| position / scale snap | `transform.position\s*=`, `localPosition\s*=`, `localScale\s*=` outside Update / LateUpdate | `DOMove` / `DOScale` / `DOLocalMove`, or SmoothDamp in Update |
| scene cut | `SceneManager.LoadScene` | fader canvas: fade to black, `LoadSceneAsync`, fade back |
| animator snaps | `Animator.Play(` with no transition, transitions with Transition Duration 0 / `Has Exit Time` jumps | `CrossFade(state, 0.15f)`, non-zero transition durations |
| tween kill | `DOKill(`, `LeanTween.cancel`, `StopCoroutine` | kill then tween from current |
| particles | `ParticleSystem.Clear`, `Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear)` | `Stop(true, StopEmitting)` |
| audio | `AudioSource.Play/Stop` on music | `DOFade` on the AudioSource, or AudioMixer snapshots `TransitionTo(t)` |

Also check: `Time.timeScale = 0` pauses (UI tweens need `SetUpdate(true)` / unscaled time), UI
Toolkit `style.display = None` (use opacity + transition), Timeline clips with no ease-in/out.
Runtime check: Unity Recorder (Image Sequence, PNG, 30 fps, game view) -> `frame-jumps.mjs --frames`,
or a WebGL build -> `--html` (taps reach the canvas as touches).

## Godot 4 (GDScript / C#)

`visible =`, `hide()`, `show()`, `queue_free()`, `add_child(`, `texture =`, `modulate =`, `text =`,
`position =` / `global_position =` outside `_process`, `change_scene_to_*`, `emitting = false` +
`restart()`, `AnimationPlayer.play(` with no blend. Eased: `create_tween().tween_property(node,
"modulate:a", 0.0, 0.25).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN)` then `.tween_callback(queue_free)`;
`AnimationPlayer.play(name, 0.2)` (custom blend). Runtime: `--write-movie out/f.png` or a web export.

## Phaser 3

`setVisible(`, `setAlpha(0|1)`, `destroy()`, `setTexture(`, `setText(`, `setPosition(`,
`scene.start(` (cut), `scene.switch(`. Eased: `this.tweens.add({ targets, alpha: 0, duration: 250,
ease: 'Sine.easeIn', onComplete: () => obj.destroy() })`, camera `fadeOut` / `fadeIn` around scene
changes, `cameras.main.pan(x, y, 800, 'Cubic.easeInOut')`.

## PixiJS / Three.js / custom canvas

Pixi: `visible =`, `alpha =`, `removeChild`, `destroy(`, `texture =`, `text =`; ease with the app's
ticker or GSAP (`gsap.to(obj, { alpha: 0, duration: 0.25, ease: 'sine.in' })`). Three: `visible =`,
`scene.remove(`, `material.opacity =` (needs `transparent: true`), `position.set(` in handlers, camera
jumps; ease with GSAP or a lerp in the render loop (`x += (target - x) * (1 - exp(-k dt))`).

## Plain web / DOM / CSS

`display: none` / `hidden` / `classList.toggle` with no transition, `innerHTML =` / `textContent =`
swaps, `remove()`, `style.left =`. Eased: `opacity` + `transform` with `transition` or the Web
Animations API (`el.animate([...], { duration: 250, easing: 'ease-out' })`), remove on `transitionend`
/ `animation.finished`. Note: CSS transitions run on the compositor and are not slowed by
`frame-jumps.mjs`; record a video for those and use `--frames`.
