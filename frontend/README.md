# TaskFlow frontend

React + TypeScript + Vite client for the TaskFlow API. See the
[repository README](../README.md) for setup, architecture and the API table.

```bash
npm install
npm run dev   # http://localhost:5173, proxies /api to http://localhost:5000
npm run build # production build into dist/
```

For a separately hosted build, set `VITE_API_URL` to the API origin before
building (see `src/api.ts`).
