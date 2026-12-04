import assert from "node:assert/strict";
import test from "node:test";
import { resolveImportedModelRequest } from "../src/imported-model-routing.js";

test("uses the bundled model when the preview URL has no query", () => {
  assert.equal(resolveImportedModelRequest(""), null);
});

test("resolves only the selected model file with its session token", () => {
  const session = "0123456789abcdef0123456789abcdef";
  assert.deepEqual(
    resolveImportedModelRequest("?model=imported&session=" + session),
    {
      rootUrl: "https://desktop-pet-avatars.local/",
      fileName: "model.glb?session=" + session,
    },
  );
});

test("rejects missing or malformed imported model sessions", () => {
  assert.throws(() => resolveImportedModelRequest("?model=imported"));
  assert.throws(() => resolveImportedModelRequest("?model=imported&session=not-a-guid"));
});

test("rejects duplicate and unexpected preview query parameters", () => {
  const session = "0123456789abcdef0123456789abcdef";
  assert.throws(() => resolveImportedModelRequest("?model=imported&model=imported&session=" + session));
  assert.throws(() => resolveImportedModelRequest("?model=imported&session=" + session + "&path=other/model.glb"));
});
