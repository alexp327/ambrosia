# ADR-0014: Users are local rows; the identity provider is an external key

## Status

Accepted.

## Context

Ambrosia had one user: a UUID from configuration, stamped on every Review and
Backlog Entry, behind Caddy basic auth. Supporting multiple Users means signing
people in with Clerk. Clerk identifies users with its own string IDs
(`user_2ab…`), not UUIDs.

There were two options. Store the Clerk ID directly in `user_id`, changing the
column to text with no users table. Or keep a local `users` table with a Guid
key and record the Clerk ID as one column on it.

## Decision

A local `users` table: `id` (Guid, the key everything references),
`clerk_user_id` (unique, nullable), `created_at`. `reviews.user_id` and
`backlog_entries.user_id` become foreign keys to it. Nothing else about a User
is stored. Name, email and avatar come from Clerk, in the browser.

A row is created the first time an unknown Clerk ID makes an authenticated
request. There is no webhook. Sign-up is invite-only in Clerk, which is what
limits who gets that far.

The API validates Clerk's JWTs with standard `JwtBearer` and resolves the
current User per request. Handlers see a Guid and never a Clerk ID.

## Consequences

- Changing identity providers changes one column and the JWT configuration.
  No foreign keys and no queries change.
- Existing data keeps its Guids. The migration creates `users` rows from the
  existing `user_id`s with `clerk_user_id` null, and each environment binds its
  owner's Clerk ID to that row.
- The binding has to happen **before** that owner first signs in. Otherwise
  first sign-in creates a new, empty User, and binding then breaks the unique
  index.
- No personal data is stored, so nothing has to be synced with Clerk. Deleting a
  User is out of scope and done by hand.
