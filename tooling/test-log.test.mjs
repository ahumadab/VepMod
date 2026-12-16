import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { test } from "node:test";
import { fileURLToPath } from "node:url";
import { summarizeLog } from "./test-log.mjs";

const log = [
    "[Warning:Repo Steam Networking] RepoSteamNetworkManager already initialized!",
    "[Info   :VepMod.PlayerAvatarPatch] 23:01:02.788 Local player VieuxPoulpe, Master: True",
    "[Debug  :VepMod.HallucinationBodyPose] 23:01:54.147 Body pose of Hallucination_VieuxPoulpe: CheckingMap, Still",
    "[Warning:VepMod.HallucinationMovement] 23:09:55.776 Controller off NavMesh at (-10.08, 6.90, 7.54)",
    "[Warning:VepMod.HallucinationMovement] 23:09:55.793 Controller off NavMesh at (-10.08, 6.90, 7.54)",
    "[Warning:VepMod.HallucinationMovement] 23:09:55.810 Controller off NavMesh at (-10.08, 6.90, 7.54)",
    "[Info   :VepMod.HallucinationDevTools] 23:12:23.730 DevTools: 50 renderers of Hallucination_VieuxPoulpe",
    "[Error  : Unity Log] Can't remove AudioSource because AudioLowPassFilter depends on it",
    "[Error  : Unity Log] Can't remove AudioSource because AudioLowPassFilter depends on it",
    "[Error  :Imperium Repo] [NET] Trying to dispatch to clients from non-host. Blocked by Imperium policy.",
].join("\r\n");

test("keeps VepMod's lines and the game's errors, not another mod's, heads each level, folds repeats", () => {
    assert.deepEqual(summarizeLog(log), [
        "--- 23:01:02.788 level start, local player VieuxPoulpe, Master: True",
        "23:01:54.147 Debug HallucinationBodyPose: Body pose of Hallucination_VieuxPoulpe: CheckingMap, Still",
        "23:09:55.776 Warning HallucinationMovement: Controller off NavMesh at (-10.08, 6.90, 7.54) ×3",
        "23:12:23.730 HallucinationDevTools: DevTools: 50 renderers of Hallucination_VieuxPoulpe",
        "[Error  : Unity Log] Can't remove AudioSource because AudioLowPassFilter depends on it ×2",
    ]);
});

test("filters by the regex but keeps the level headers", () => {
    assert.deepEqual(summarizeLog(log, /Body pose/), [
        "--- 23:01:02.788 level start, local player VieuxPoulpe, Master: True",
        "23:01:54.147 Debug HallucinationBodyPose: Body pose of Hallucination_VieuxPoulpe: CheckingMap, Still",
    ]);
});

test("drops the lines the exclude regex matches", () => {
    assert.deepEqual(summarizeLog(log, undefined, /NavMesh|renderers|Can't remove/), [
        "--- 23:01:02.788 level start, local player VieuxPoulpe, Master: True",
        "23:01:54.147 Debug HallucinationBodyPose: Body pose of Hallucination_VieuxPoulpe: CheckingMap, Still",
    ]);
});

test("shows the game's errors of a launch that reached no level", () => {
    const failedLaunch = [
        "[Info   :    VepMod] com.vep.vepMod v1.1.0 has loaded!",
        "[Error  : Unity Log] Steamworks failed to initialize. Error: SteamApi_Init failed with NoSteamClient",
        "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object",
        "Stack trace:",
        "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object",
    ].join("\r\n");

    assert.deepEqual(summarizeLog(failedLaunch), [
        "no level start; the game's errors:",
        "[Error  : Unity Log] Steamworks failed to initialize. Error: SteamApi_Init failed with NoSteamClient",
        "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object ×2",
    ]);
});

const hallucinationLog = [
    "[Info   :VepMod.PlayerAvatarPatch] 23:01:02.788 Local player VieuxPoulpe, Master: True",
    "[Debug  :VepMod.HallucinationBody] 23:01:03.000 Body of Hallucination_Bob [Stalk]: lean (0, 0, 2), head (1, 0, 0)",
    "[Debug  :VepMod.HallucinationBody] 23:01:03.100 Body of Hallucination_Bob crouches",
    "[Debug  :VepMod.Hallucination] 23:01:03.200 Footstep of the Hallucination of Bob, 4.2 m from them",
    "[Debug  :VepMod.Hallucination] 23:01:03.300 Hallucination of Bob stalks",
    "[Warning:VepMod.HallucinationMovement] 23:01:03.400 Controller off NavMesh at (-10.08, 6.90, 7.54)",
    "[Debug  :VepMod.HallucinationGaze] 23:01:03.500 Gaze of Bob on the Victim",
    "[Debug  :VepMod.PhotoCamera] 23:01:03.600 Photo taken",
    "[Debug  :VepMod.VoiceSampleSharing] 23:01:03.700 Sample sent",
    "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object",
].join("\r\n");

test("leaves out the body's pose line and the footstep line by default, not the other lines of their sources", () => {
    assert.deepEqual(summarizeLog(hallucinationLog), [
        "--- 23:01:02.788 level start, local player VieuxPoulpe, Master: True",
        "23:01:03.100 Debug HallucinationBody: Body of Hallucination_Bob crouches",
        "23:01:03.300 Debug Hallucination: Hallucination of Bob stalks",
        "23:01:03.400 Warning HallucinationMovement: Controller off NavMesh at (-10.08, 6.90, 7.54)",
        "23:01:03.500 Debug HallucinationGaze: Gaze of Bob on the Victim",
        "23:01:03.600 Debug PhotoCamera: Photo taken",
        "23:01:03.700 Debug VoiceSampleSharing: Sample sent",
        "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object",
    ]);
});

test("prints the pose and footstep lines with all", () => {
    const lines = summarizeLog(hallucinationLog, undefined, undefined, { all: true });

    assert.ok(lines.includes("23:01:03.000 Debug HallucinationBody: Body of Hallucination_Bob [Stalk]: lean (0, 0, 2), head (1, 0, 0)"));
    assert.ok(lines.includes("23:01:03.200 Debug Hallucination: Footstep of the Hallucination of Bob, 4.2 m from them"));
});

test("keeps only the feature's sources, the level headers and the game's errors", () => {
    assert.deepEqual(summarizeLog(hallucinationLog, undefined, undefined, { feature: "photo" }), [
        "--- 23:01:02.788 level start, local player VieuxPoulpe, Master: True",
        "23:01:03.600 Debug PhotoCamera: Photo taken",
        "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object",
    ]);
});

test("matches the haunting feature's Hallucination sources by prefix", () => {
    const lines = summarizeLog(hallucinationLog, undefined, undefined, { feature: "haunting" });

    assert.ok(lines.includes("23:01:03.500 Debug HallucinationGaze: Gaze of Bob on the Victim"));
    assert.ok(!lines.some((line) => line.includes("VoiceSampleSharing")));
});

const script = fileURLToPath(new URL("./test-log.mjs", import.meta.url));

test("refuses an unknown feature and names the known ones", () => {
    const { status, stderr } = spawnSync(process.execPath, [script, "--feature", "nope"], { encoding: "utf8" });

    assert.notEqual(status, 0);
    assert.match(stderr, /photo, haunting, voice/);
});

test("refuses a feature option without a name", () => {
    const { status, stderr } = spawnSync(process.execPath, [script, "--feature", "--all"], { encoding: "utf8" });

    assert.notEqual(status, 0);
    assert.match(stderr, /photo, haunting, voice/);
});

test("lists the features and their sources in the help", () => {
    const { status, stdout } = spawnSync(process.execPath, [script, "--help"], { encoding: "utf8" });

    assert.equal(status, 0);
    assert.match(stdout, /--all/);
    assert.match(stdout, /photo: PhotoCamera/);
    assert.match(stdout, /haunting: .*Hallucination\*/);
    assert.match(stdout, /voice: VoiceRecorder/);
});
