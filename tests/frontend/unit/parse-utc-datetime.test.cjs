// Unit tests for parseUtcDateTime — verify correct UTC date parsing fix
const assert = require('assert');

function parseUtcDateTime(value) {
  if (!value) return null;
  var str = String(value).trim();
  if (/^\d{4}-\d{2}-\d{2}(T\d{2}:\d{2}(:\d{2})?)?$/.test(str)) {
    return new Date(str + 'Z');
  }
  return new Date(str);
}

// Test 1: Bare ISO string without Z is treated as UTC, not local
{
  const result = parseUtcDateTime('2026-06-15T14:00:00');
  assert.ok(result instanceof Date, 'should return a Date');
  assert.strictEqual(result.toISOString(), '2026-06-15T14:00:00.000Z',
    'bare ISO should be UTC 14:00');
  const expectedEpoch = Date.UTC(2026, 5, 15, 14, 0, 0, 0);
  assert.strictEqual(result.getTime(), expectedEpoch,
    'epoch should match UTC 14:00');
}

// Test 2: String with Z suffix passes through correctly
{
  const result = parseUtcDateTime('2026-06-15T14:00:00Z');
  assert.strictEqual(result.toISOString(), '2026-06-15T14:00:00.000Z');
}

// Test 3: Date-only string (no time)
{
  const result = parseUtcDateTime('2026-06-15');
  assert.strictEqual(result.toISOString(), '2026-06-15T00:00:00.000Z');
}

// Test 4: Date with seconds
{
  const result = parseUtcDateTime('2026-06-15T14:00:30');
  assert.strictEqual(result.toISOString(), '2026-06-15T14:00:30.000Z');
}

// Test 5: Null/undefined/empty
{
  assert.strictEqual(parseUtcDateTime(null), null);
  assert.strictEqual(parseUtcDateTime(undefined), null);
  assert.strictEqual(parseUtcDateTime(''), null);
  assert.strictEqual(parseUtcDateTime(0), null);
}

// Test 6: Already-offsetted string passes through
{
  const result = parseUtcDateTime('2026-06-15T14:00:00+02:00');
  assert.strictEqual(result.toISOString(), '2026-06-15T12:00:00.000Z');
}

// Test 7: BUG REGRESSION — new Date() interprets bare string as local,
// parseUtcDateTime interprets it as UTC
{
  const bareString = '2026-06-15T14:00:00';
  const wrongOld = new Date(bareString);
  const correctNew = parseUtcDateTime(bareString);
  const localOffset = new Date().getTimezoneOffset();
  if (localOffset !== 0) {
    assert.notStrictEqual(wrongOld.getTime(), correctNew.getTime(),
      'regression: new Date() and parseUtcDateTime() MUST differ in non-UTC tz');
    assert.strictEqual(correctNew.getTime() - wrongOld.getTime(), -localOffset * 60000,
      'difference should equal the local timezone offset');
  }
}

// Test 8: parseUtcDateTime gives same epoch as new Date(str + 'Z')
{
  const cases = [
    '2026-01-01T00:00:00',
    '2026-06-15T14:30:00',
    '2026-12-31T23:59:59',
    '2025-03-01T08:00:00'
  ];
  for (const tc of cases) {
    const result = parseUtcDateTime(tc);
    const expected = new Date(tc + 'Z');
    assert.strictEqual(result.getTime(), expected.getTime(),
      `parseUtcDateTime("${tc}") should equal new Date("${tc}Z")`);
  }
}

// Test 9: Whitespace and trailing garbage
{
  {
    const result = parseUtcDateTime('  2026-06-15T14:00:00  ');
    assert.strictEqual(result.toISOString(), '2026-06-15T14:00:00.000Z',
      'should trim whitespace');
  }
  {
    const result = parseUtcDateTime('not-a-date');
    assert.ok(Number.isNaN(result.getTime()),
      'non-date string should produce invalid Date');
  }
}

// Test 10: All bare-UTC fields from real backend responses parse correctly
{
  const backendFields = {
    startAtUtc: '2026-05-23T15:00:00',
    endAtUtc: '2026-05-23T17:15:00',
    createdAtUtc: '2026-05-20T09:30:00',
    validatoAtUtc: '2026-05-23T15:05:00',
    cancelledAtUtc: '2026-05-22T10:00:00',
    ticketEmailSentAtUtc: '2026-05-21T12:00:00',
    linkedAtUtc: '2026-01-15T08:00:00',
    lastLoginAtUtc: '2026-05-23T14:30:00',
    passwordChangedAtUtc: '2026-04-01T00:00:00'
  };
  for (const [key, value] of Object.entries(backendFields)) {
    const result = parseUtcDateTime(value);
    const expected = new Date(value + 'Z');
    assert.strictEqual(result.getTime(), expected.getTime(),
      `field "${key}" with value "${value}" should parse as UTC`);
  }
}

console.log('All 10 parseUtcDateTime test suites passed.');
