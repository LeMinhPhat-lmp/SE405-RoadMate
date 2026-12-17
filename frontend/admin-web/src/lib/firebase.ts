import { getApps, initializeApp, type FirebaseApp } from 'firebase/app';
import { getAuth, signInWithEmailAndPassword, signOut, type Auth } from 'firebase/auth';

const firebaseConfig = {
  apiKey: import.meta.env.VITE_FIREBASE_API_KEY?.trim() || '',
  authDomain: import.meta.env.VITE_FIREBASE_AUTH_DOMAIN?.trim() || '',
  projectId: import.meta.env.VITE_FIREBASE_PROJECT_ID?.trim() || '',
  appId: import.meta.env.VITE_FIREBASE_APP_ID?.trim() || '',
};

export const isFirebaseConfigured = Boolean(
  firebaseConfig.apiKey && firebaseConfig.projectId && firebaseConfig.authDomain
);

let cachedAuth: Auth | null = null;

function ensureFirebaseAuth(): Auth {
  if (cachedAuth) return cachedAuth;
  if (!isFirebaseConfigured) {
    throw new Error('Firebase Web SDK is not configured. Set VITE_FIREBASE_* in .env or use Dev Auth.');
  }
  const app: FirebaseApp = getApps().length > 0 ? getApps()[0] : initializeApp(firebaseConfig);
  cachedAuth = getAuth(app);
  return cachedAuth;
}

export async function firebaseSignIn(email: string, password: string): Promise<{ uid: string; email: string | null; idToken: string }> {
  const auth = ensureFirebaseAuth();
  const credential = await signInWithEmailAndPassword(auth, email, password);
  const idToken = await credential.user.getIdToken(true);
  return {
    uid: credential.user.uid,
    email: credential.user.email,
    idToken,
  };
}

export async function getFreshFirebaseToken(): Promise<string | null> {
  if (!isFirebaseConfigured) return null;
  const auth = ensureFirebaseAuth();
  const user = auth.currentUser;
  if (!user) return null;
  return user.getIdToken();
}

export async function firebaseSignOut(): Promise<void> {
  if (!isFirebaseConfigured || !cachedAuth) return;
  await signOut(cachedAuth);
}
