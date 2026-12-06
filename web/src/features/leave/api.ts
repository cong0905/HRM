import { hrmClient, secureFetch } from "../../api/client";
import { unwrap, type Schema } from "../shared/api";

export type Leave = Schema<"LeaveRecordResponse"> & { leaveTypeCode?: string };
export type LeaveInput = Schema<"CreateLeaveRequest"> & { leaveTypeCode?: string };
export type LeaveType = { code: string; label: string; paid: boolean; usesAnnualBalance: boolean };
export type LeaveTeamFilters = { employeeId?: string; year?: number; status?: string; from?: string; to?: string; keyword?: string };
export const leaveTypeLabels: Record<string, string> = {
  Annual: "Phép năm", Sick: "Phép ốm", Unpaid: "Phép không lương", Personal: "Nghỉ việc riêng", Maternity: "Nghỉ thai sản",
};
export const leaveApi = {
  types: async (signal?: AbortSignal): Promise<LeaveType[]> => {
    const response = await secureFetch("/api/v1/leave-requests/types", { signal });
    if (!response.ok) throw new Error("Không tải được loại nghỉ phép.");
    return response.json();
  },
  mine: async (page: number, signal?: AbortSignal) => unwrap(await hrmClient.GET("/api/v1/me/leave-requests", { params: { query: { page, pageSize: 20 } }, signal })),
  team: async (query: LeaveTeamFilters & { page: number; pageSize: number }, signal?: AbortSignal) => unwrap(await hrmClient.GET("/api/v1/leave-requests", { params: { query }, signal })),
  ownBalances: async (year: number, signal?: AbortSignal) => unwrap(await hrmClient.GET("/api/v1/me/leave-balances", { params: { query: { year } }, signal })),
  balances: async (employeeId: string, year: number, signal?: AbortSignal) => unwrap(await hrmClient.GET("/api/v1/leave-balances", { params: { query: { employeeId, year } }, signal })),
  grantBalance: async (body: Schema<"GrantLeaveBalanceRequest">, key: string) =>
    unwrap(await hrmClient.POST("/api/v1/leave-balances/grant", { params: { header: { "Idempotency-Key": key } }, body })),
  create: async (body: LeaveInput, key: string) => unwrap(await hrmClient.POST("/api/v1/leave-requests", { params: { header: { "Idempotency-Key": key } }, body })),
  get: async (id: string) => unwrap(await hrmClient.GET("/api/v1/leave-requests/{id}", { params: { path: { id } } })),
  decide: async (mode: "approve" | "reject" | "cancel", id: string, body: Schema<"ApproveLeaveRequest">, key: string) => {
    const params = { path: { id }, header: { "Idempotency-Key": key } };
    if (mode === "approve") return unwrap(await hrmClient.POST("/api/v1/leave-requests/{id}/approve", { params, body }));
    if (mode === "reject") return unwrap(await hrmClient.POST("/api/v1/leave-requests/{id}/reject", { params, body }));
    return unwrap(await hrmClient.POST("/api/v1/leave-requests/{id}/cancel", { params, body }));
  },
};
