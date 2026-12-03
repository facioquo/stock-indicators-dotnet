// Packs the library, with the guidance server beside it, into tools/guidance/feed/ as two local versions,
// and a third library version without the server, for smoke.ts and verify-package.ts. smoke.ts packs on
// its own unless given --no-pack.
//
//   node tools/guidance/pack.ts
import { packLibrary, serverless, versions } from './common.ts';

packLibrary();
console.log(`packed ${versions.join(', ')} with the guidance server, and ${serverless} without it`);
