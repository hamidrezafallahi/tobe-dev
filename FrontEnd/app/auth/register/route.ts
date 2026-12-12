import { passwordAuth } from "@lib/server/passwordAuth";

export async function POST(req: Request) {
  return passwordAuth(req, "register");
}
