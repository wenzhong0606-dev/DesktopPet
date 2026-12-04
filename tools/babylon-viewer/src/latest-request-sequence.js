export function createLatestRequestSequence() {
  let latestRequestId = 0;

  return {
    begin() {
      latestRequestId += 1;
      return latestRequestId;
    },
    isCurrent(requestId) {
      return Number.isSafeInteger(requestId) && requestId === latestRequestId;
    },
    invalidate() {
      latestRequestId += 1;
      return latestRequestId;
    },
  };
}
