import assert from "node:assert/strict";
import { test } from "node:test";
import { previewProblems } from "./thunderstore-preview.mjs";

const image = (path) => `<img src="https://raw.githubusercontent.com/ahumadab/VepMod/main/${path}">`;

test("accepts a page whose images exist, and a tag written as code", () => {
    const html = `<p>${image("thunderstore/a.webp")} <code>&lt;version&gt;</code></p>`;

    assert.deepEqual(previewProblems(html, () => true), []);
});

test("names an image found nowhere, and a tag Thunderstore shows as text", () => {
    const problems = previewProblems(`${image("thunderstore/b.webp")}<p>&lt;video src="a.mp4"&gt;</p>`, () => false);

    assert.deepEqual(problems, [
        "thunderstore/b.webp is missing from the working tree.",
        "Thunderstore shows <video as text.",
    ]);
});
