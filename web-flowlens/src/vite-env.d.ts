/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_FLOWLENS_API_URL?: string;
  readonly VITE_FLOWLENS_WS_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
