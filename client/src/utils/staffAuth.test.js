import test from "node:test";
import assert from "node:assert/strict";
import { Buffer } from "node:buffer";
import {
  canAccessStaffRoles,
  getStaffSession,
  STAFF_ROLES,
  STAFF_ROLE_ROUTES,
} from "./staffAuth.js";

const createUnsignedTestToken = (claims) => {
  const encode = (value) =>
    Buffer.from(JSON.stringify(value)).toString("base64url");
  return `${encode({ alg: "none", typ: "JWT" })}.${encode(claims)}.`;
};

for (const [roleKey, role] of Object.entries(STAFF_ROLES)) {
  test(`routes ${roleKey} to its authorized dashboard`, () => {
    const token = createUnsignedTestToken({
      role,
      exp: Math.floor(Date.now() / 1000) + 600,
    });

    const session = getStaffSession(token);
    assert.equal(session.role, role);
    assert.equal(session.destination, STAFF_ROLE_ROUTES[role]);
  });
}

test("rejects an expired staff token", () => {
  const token = createUnsignedTestToken({
    role: STAFF_ROLES.INTERVIEWER,
    exp: Math.floor(Date.now() / 1000) - 1,
  });

  assert.throws(() => getStaffSession(token), /expired/i);
});

test("rejects a token without an authorized Admission role", () => {
  const token = createUnsignedTestToken({
    role: "Applicant",
    exp: Math.floor(Date.now() / 1000) + 600,
  });

  assert.throws(() => getStaffSession(token), /not authorized/i);
});

test("SuperAdmin bypasses every staff workspace role restriction", () => {
  for (const role of Object.values(STAFF_ROLES)) {
    assert.equal(
      canAccessStaffRoles(STAFF_ROLES.SUPER_ADMIN, [role]),
      true
    );
  }
});

test("non-SuperAdmin roles remain restricted to their assigned workspace", () => {
  assert.equal(
    canAccessStaffRoles(STAFF_ROLES.INTERVIEWER, [STAFF_ROLES.INTERVIEWER]),
    true
  );
  assert.equal(
    canAccessStaffRoles(STAFF_ROLES.INTERVIEWER, [STAFF_ROLES.BOARD]),
    false
  );
});
