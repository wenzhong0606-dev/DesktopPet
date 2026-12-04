export function resolveImportedModelRequest(search) {
  const query = new URLSearchParams(search);
  if ([...query].length === 0) return null;

  if (
    query.get("model") !== "imported" ||
    query.getAll("model").length !== 1 ||
    query.getAll("session").length !== 1 ||
    [...query.keys()].some((key) => key !== "model" && key !== "session")
  ) {
    throw new Error("预览页面收到不支持的模型请求。");
  }

  const session = query.get("session") ?? "";
  if (!/^[0-9a-f]{32}$/.test(session)) {
    throw new Error("导入模型会话标识无效。");
  }

  return {
    rootUrl: "https://desktop-pet-avatars.local/",
    fileName: "model.glb?session=" + session,
  };
}
