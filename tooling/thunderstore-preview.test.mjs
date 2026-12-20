import assert from "node:assert/strict";
import { test } from "node:test";
import { previewProblems } from "./thunderstore-preview.mjs";

const image = (path) => `<img src="https://raw.githubusercontent.com/ahumadab/VepMod/main/${path}">`;

test("accepts a page whose images exist and whose tags Thunderstore allows", () => {
    assert.deepEqual(previewProblems(`<p>${image("thunderstore/a.webp")}</p>`, () => true), []);
});

test("names an image found nowhere, and a tag Thunderstore shows as text", () => {
    const problems = previewProblems(`${image("thunderstore/b.webp")}<p>&lt;video src="a.mp4"&gt;</p>`, () => false);

    assert.deepEqual(problems, [
        "thunderstore/b.webp is neither on main nor in the working tree.",
        "Thunderstore shows <video as text.",
    ]);
});
