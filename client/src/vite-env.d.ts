/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Id de la cuenta de demo del seed; si está, el cliente la ofrece sola. */
  readonly VITE_DEMO_ACCOUNT_ID?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
