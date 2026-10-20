import { ClerkProvider, Show, SignIn, useAuth } from "@clerk/react";
import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, type ReactNode } from "react";
import { onSignedOut } from "@/lib/api";
import { clerkPublishableKey } from "@/lib/config";

/**
 * The whole app is behind sign-in: signed out, Clerk's sign-in is the only
 * thing on the screen. There is no sign-up route; Users are invited from the
 * Clerk dashboard, and the instance refuses anyone else.
 *
 * Inside the query client's provider, because the session decides what the
 * cache may hold.
 */
export function Session({ children }: { children: ReactNode }) {
  if (clerkPublishableKey === "") {
    return (
      <main className="mx-auto max-w-2xl p-4">
        <p>Sign-in is not configured for this deployment.</p>
      </main>
    );
  }

  return (
    <ClerkProvider publishableKey={clerkPublishableKey}>
      <SessionEffects />
      <Show when="signed-out">
        <main className="flex min-h-svh items-center justify-center p-4">
          {/* Hash routing, so a deep link survives signing in. The footer is
              Clerk's "Sign up" prompt, which nobody can act on. */}
          <SignIn routing="hash" appearance={{ elements: { footerAction: "hidden" } }} />
        </main>
      </Show>
      <Show when="signed-in">{children}</Show>
    </ClerkProvider>
  );
}

/**
 * The two things the session owns. One: whenever the signed-in User changes,
 * by signing out or switching, the query cache goes, so no list the last User
 * saw can render for the next. Two: an API 401 means the session is over, so
 * it ends here too and the User lands on sign-in rather than an error.
 */
function SessionEffects() {
  const { userId, signOut } = useAuth();
  const queryClient = useQueryClient();
  const previous = useRef(userId);

  useEffect(() => {
    if (previous.current === userId) return;
    previous.current = userId;
    queryClient.clear();
  }, [userId, queryClient]);

  useEffect(() => onSignedOut(() => void signOut()), [signOut]);

  return null;
}
