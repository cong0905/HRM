import { useRef } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ApiClientError } from "../../api/types";

function newReceiptKey(): string {
  if (crypto.randomUUID) return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6]! & 0x0f) | 0x40;
  bytes[8] = (bytes[8]! & 0x3f) | 0x80;
  const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, "0")).join("");
  return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join("-");
}

/** Keep the same receipt for a manual retry with identical input after an uncertain response. */
export class CommandReceipt {
  private previous?: { payload: string; key: string };
  keyFor(value: unknown): string {
    const payload = JSON.stringify(value);
    if (!this.previous || this.previous.payload !== payload) this.previous = { payload, key: newReceiptKey() };
    return this.previous.key;
  }
  clear() { this.previous = undefined; }
}

export function useCommand<V, R>(execute: (values: V, key: string) => Promise<R>, keys: string[], onSuccess: (result: R) => void, scope = "") {
  const receipt = useRef(new CommandReceipt());
  const client = useQueryClient();
  const refresh = () => Promise.all(keys.map(key => client.invalidateQueries({ queryKey: [key] })));
  return useMutation({
    mutationFn: (values: V) => execute(values, receipt.current.keyFor({ scope, values })), retry: false,
    onSuccess: async result => { receipt.current.clear(); await refresh(); onSuccess(result); },
    onError: async error => { if (error instanceof ApiClientError && error.isConflict) await refresh(); },
  });
}
