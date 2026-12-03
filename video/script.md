# RehabLens

> Project video. One "##" block per scene; each id has a matching function in scenes.js.
> The app screens are Unity Editor previews with sample data, not phone recordings.

## problem
When you exercise at home, nobody is there to count your reps or check your form. [#app] {RehabLens|rehab lens} uses your phone camera to do both.

## choose
You pick one of [#ten] ten exercises, such as squats, lunges or a plank. [#how] The app shows how to do it, and [#place] where to put your phone.

## ready
Before you begin, the app checks the [#light] light, your [#distance] distance and your [#angle] camera angle. [#countdown] Then it counts down from three.

## track
While you move, a pose model from {MediaPipe|media pipe} finds [#points] thirty-three points on your body. [#local] The model runs on the phone, so your video is never uploaded.

## count
From those points, the app measures your joint angles. [#knee] In a squat, your knee has to bend to about [#deep] one hundred degrees. [#up] The rep counts when you stand up straight again.

## feedback
If your form slips for more than a moment, the [#red] screen edges turn red. [#sound] You hear an alert and a spoken tip that says what to fix. [#buzz] The phone also vibrates.

## history
After the set, you see your [#reps] reps and your form score. [#saved] Every set is saved on your phone, with [#charts] charts and a [#export] spreadsheet export.

## team
We built the app in Unity, and split the project into four parts. [#one] Camera and pose tracking. [#two] The exercise engine and coaching. [#three] The live session and interface. [#four] History, data and screens.

## outro {hold=1.8}
{RehabLens|rehab lens} counts your reps and checks your form while you exercise. [#safety] It is not a medical device, so stop if you feel pain.
