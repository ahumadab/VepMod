// npm run preview:thunderstore: renders thunderstore/README.md with Thunderstore's own Markdown, into
// dist/thunderstore-preview.html, before a release puts it online.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";
import { pathToFileURL } from "node:url";

// The page reads its images from main: a branch's new image shows from the working tree instead.
const fromMain = /https:\/\/raw\.githubusercontent\.com\/ahumadab\/VepMod\/main\/([^"'\s)]+)/g;

export function previewProblems(html, exists) {
    const missing = [...html.matchAll(fromMain)].map((match) => match[1]).filter((path) => !exists(path));
    // Thunderstore prints the tags it does not allow (<video>, <iframe>…) as text.
    const escaped = html.match(/&lt;\/?[a-z]+/gi) ?? [];
    return [
        ...missing.map((path) => `${path} is neither on main nor in the working tree.`),
        ...escaped.map((tag) => `Thunderstore shows ${tag.replace("&lt;", "<")} as text.`),
    ];
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
    const response = await fetch("https://thunderstore.io/api/experimental/frontend/render-markdown/", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ markdown: readFileSync("thunderstore/README.md", "utf8") }),
    });
    if (!response.ok) throw new Error(`Thunderstore answered ${response.status}.`);
    const { html } = await response.json();
    const local = html.replace(fromMain, (url, path) => (existsSync(path) ? pathToFileURL(resolve(path)).href : url));
    mkdirSync("dist", { recursive: true });
    const style = "body{background:#1d1d2b;color:#ddd;font-family:sans-serif;max-width:900px;margin:auto}img{max-width:100%}";
    const page = `<!doctype html><meta charset="utf-8"><style>${style}</style>${local}`;
    writeFileSync("dist/thunderstore-preview.html", page);
    console.log(`Open ${resolve("dist/thunderstore-preview.html")}`);
    const problems = previewProblems(html, existsSync);
    for (const problem of problems) console.error(problem);
    if (problems.length > 0) process.exit(1);
}
