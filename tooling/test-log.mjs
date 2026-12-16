// Prints VepMod's lines and the game's errors from the BepInEx logs of the last in-game test, one section per instance
// and per level:
//   node tooling/test-log.mjs [profile] [--grep <regex>] [--exclude <regex>] [--feature <name>] [--all] [--help]
//   Regexes are case-sensitive: a case-blind STALK also matches every periodic [StalkApproach] body line.
//   The Hallucination body's periodic pose line and the footstep line are left out unless --all is given; --feature
//   keeps the lines of that feature's log sources (--help lists them). Level headers and the game's errors stay.
// Reads the profile's LogOutput.log* (VieuxPoulpe by default) written within half an hour of the newest: a two-instance
// test writes two at once, each game taking LogOutput.log or the next LogOutput.log.<n> another game does not hold open,
// so a file left by an older launch keeps its number. The same message repeated in a row prints once, with ×count.
import { readdirSync, readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const RecentWindow = 30 * 60 * 1000; // ms before the newest file

const vepModLine = /^\[(\w+)\s*:VepMod\.(\w+)\] (\S+) (.*)$/;
const levelStart = /Local player (.*), Master: (\w+)/;
// The game's errors reach BepInEx through Unity's log; another mod's carry its own source.
const gameError = /^\[(Error|Fatal)\s*: Unity Log\]/;
// Copies the messages of HallucinationBody.LogPose, logged every HallucinationBody.LogInterval by each Hallucination
// of a dev build, and of Hallucination.PlayMediumFootstep.
const periodicLine = /^Body of .* \[.*\]: lean |^Footstep of the Hallucination of /;

const features = {
    photo: ["PhotoCamera", "PhotoRender", "PhotoFlash", "Photo", "LensStare", "Imitations", "DevTools", "PhotoCameraDevPage"],
    haunting: [
        "EnemyWhispral", "EnemyWhispralAnim", "Haunting", "Imitations", "LethalHallucinations", "DilatedPupils", "Whispers",
        "SpectatePatch", "Hallucination*", "WhispralDevPage", "DevTools",
    ],
    voice: [
        "VoiceRecorder", "VoiceSampleSharing", "VoiceFormatResolver", "VoiceBankMigrationPatch", "VoiceDevPage", "Imitations",
    ],
};

const belongsTo = (feature, source) =>
    features[feature].some((name) => (name.endsWith("*") ? source.startsWith(name.slice(0, -1)) : source === name));

/**
 * VepMod's lines and the game's errors of one log, a header at each level start, consecutive repeats folded into
 * ×count. A log that reached no level gives the game's errors alone: a launch can fail before VepMod logs anything.
 */
export function summarizeLog(text, grep, exclude, { all = false, feature } = {}) {
    const lines = [];
    const errors = new Map();
    let levels = 0;
    let previous;
    let repeats = 0;
    const flush = () => {
        if (repeats > 1) lines[lines.length - 1] += ` ×${repeats}`;
        repeats = 0;
    };
    for (const line of text.split(/\r?\n/)) {
        let key;
        let printed;
        if (gameError.test(line)) {
            errors.set(line, (errors.get(line) ?? 0) + 1);
            key = printed = line;
        } else {
            const match = line.match(vepModLine);
            if (!match) continue;
            const [, level, source, time, message] = match;
            const start = levelStart.exec(message);
            if (start) {
                flush();
                previous = undefined;
                levels++;
                lines.push(`--- ${time} level start, local player ${start[1]}, Master: ${start[2]}`);
                continue;
            }
            if ((!all && periodicLine.test(message)) || (feature && !belongsTo(feature, source))) continue;
            key = `${level} ${source} ${message}`;
            printed = `${time} ${level === "Info" ? "" : `${level} `}${source}: ${message}`;
        }
        if ((grep && !grep.test(line)) || exclude?.test(line)) continue;
        if (key === previous) {
            repeats++;
            continue;
        }
        flush();
        previous = key;
        repeats = 1;
        lines.push(printed);
    }
    flush();
    if (levels === 0 && errors.size > 0) {
        return [
            "no level start; the game's errors:",
            ...[...errors].map(([line, count]) => (count > 1 ? `${line} ×${count}` : line)),
        ];
    }
    return lines;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
    const args = process.argv.slice(2);
    if (args.includes("--help")) {
        console.log(
            [
                "node tooling/test-log.mjs [profile] [--grep <regex>] [--exclude <regex>] [--feature <name>] [--all]",
                "  profile             Thunderstore profile, VieuxPoulpe by default",
                "  --grep <regex>      keeps the lines it matches",
                "  --exclude <regex>   drops the lines it matches",
                "  --feature <name>    keeps the lines of the feature's log sources",
                "  --all               keeps the Hallucination body's pose line and the footstep line, which --grep needs",
                "Features (a source ending in * matches every source starting with the rest):",
                ...Object.entries(features).map(([name, sources]) => `  ${name}: ${sources.join(", ")}`),
            ].join("\n"),
        );
        process.exit(0);
    }
    const allIndex = args.indexOf("--all");
    const all = allIndex >= 0;
    if (all) args.splice(allIndex, 1);
    const featureIndex = args.indexOf("--feature");
    const feature = featureIndex < 0 ? undefined : args.splice(featureIndex, 2)[1];
    if (featureIndex >= 0 && !Object.hasOwn(features, feature ?? "")) {
        console.error(`Unknown feature ${feature}; the features: ${Object.keys(features).join(", ")}`);
        process.exit(1);
    }
    const grepIndex = args.indexOf("--grep");
    const grep = grepIndex < 0 ? undefined : new RegExp(args.splice(grepIndex, 2)[1]);
    const excludeIndex = args.indexOf("--exclude");
    const exclude = excludeIndex < 0 ? undefined : new RegExp(args.splice(excludeIndex, 2)[1]);
    const profile = args[0] ?? "VieuxPoulpe";
    const folder = join(
        process.env.APPDATA,
        "Thunderstore Mod Manager", "DataFolder", "REPO", "profiles", profile, "BepInEx",
    );
    const logs = readdirSync(folder)
        .filter((name) => name.startsWith("LogOutput.log"))
        .map((name) => ({ name, modified: statSync(join(folder, name)).mtimeMs }))
        .sort((a, b) => b.modified - a.modified);
    for (const { name, modified } of logs.filter(({ modified }) => modified >= logs[0].modified - RecentWindow)) {
        console.log(`=== ${name}, written ${new Date(modified).toLocaleString()}`);
        console.log(summarizeLog(readFileSync(join(folder, name), "utf8"), grep, exclude, { all, feature }).join("\n"));
    }
}
