import assert from 'node:assert/strict';
import test from 'node:test';
import {
  analyzeNationalId,
  calculateAgeYears,
  evaluateDateOfBirth,
  evaluateNationalIdDob,
} from './nationalIdDob.js';

const refToday = new Date(2026, 11, 10); // 2026-12-10

test('analyzeNationalId extracts DOB and governorate from valid 14-digit National ID', () => {
  const result = analyzeNationalId('30905152100469');
  assert.equal(result.isComplete, true);
  assert.equal(result.isDatePartValid, true);
  assert.equal(result.inferredDateString, '2009-05-15');
  assert.equal(result.governorate, 'Giza');
});

test('analyzeNationalId handles 1900s century digit and invalid calendar dates', () => {
  const nineteenth = analyzeNationalId('29912310100123');
  assert.equal(nineteenth.isDatePartValid, true);
  assert.equal(nineteenth.inferredDateString, '1999-12-31');
  assert.equal(nineteenth.governorate, 'Cairo');

  const invalidMonth = analyzeNationalId('30913152100469');
  assert.equal(invalidMonth.isComplete, true);
  assert.equal(invalidMonth.isDatePartValid, false);
  assert.equal(invalidMonth.inferredDateString, null);

  const nonLeapFeb29 = analyzeNationalId('30902292100469');
  assert.equal(nonLeapFeb29.isDatePartValid, false);

  const leapFeb29 = analyzeNationalId('30802292100469');
  assert.equal(leapFeb29.isDatePartValid, true);
  assert.equal(leapFeb29.inferredDateString, '2008-02-29');
});

test('evaluateNationalIdDob returns review when incomplete, ok when within policy, error when invalid or over age', () => {
  const incomplete = evaluateNationalIdDob('3090515', refToday);
  assert.equal(incomplete.status, 'review');
  assert.equal(incomplete.isValid, false);

  const valid = evaluateNationalIdDob('30905152100469', refToday);
  assert.equal(valid.status, 'ok');
  assert.equal(valid.isValid, true);
  assert.equal(valid.error, null);
  assert.equal(valid.inferredDateString, '2009-05-15');

  // Exact Oct 1st boundary: 2008-10-01 is 18 on 2026-10-01 -> valid
  const exactBoundary = evaluateNationalIdDob('30810012100469', refToday);
  assert.equal(exactBoundary.status, 'ok');
  assert.equal(exactBoundary.isValid, true);

  // One day older: 2008-09-30 -> invalid
  const overBoundary = evaluateNationalIdDob('30809302100469', refToday);
  assert.equal(overBoundary.status, 'error');
  assert.equal(overBoundary.isValid, false);

  // Screenshot example 30802202100469 -> 2008-02-20 -> invalid
  const screenshotId = evaluateNationalIdDob('30802202100469', refToday);
  assert.equal(screenshotId.inferredDateString, '2008-02-20');
  assert.equal(screenshotId.status, 'error');
  assert.equal(screenshotId.isValid, false);
  assert.match(screenshotId.error, /18 years or younger/);

  // Invalid century / date segment in 14-digit ID
  const invalidSegment = evaluateNationalIdDob('40905152100469', refToday);
  assert.equal(invalidSegment.status, 'error');
  assert.equal(invalidSegment.isValid, false);
  assert.match(invalidSegment.error, /valid Date of Birth/);
});

test('evaluateDateOfBirth checks upper bound (too young) as well', () => {
  const tooYoung = evaluateDateOfBirth('2026-01-01', refToday);
  assert.equal(tooYoung.isValid, false);
});

test('calculateAgeYears computes exact integer age', () => {
  assert.equal(calculateAgeYears('2009-05-15', refToday), '17');
  assert.equal(calculateAgeYears('2008-02-20', refToday), '18');
  assert.equal(calculateAgeYears('', refToday), '');
});
