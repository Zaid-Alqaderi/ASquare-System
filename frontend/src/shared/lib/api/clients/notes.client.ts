import { API_PATHS } from "../api.config";
import { requestInternalJson, requestInternalJsonOrNotFound } from "../client/api.client";
import { parsePersonalNote, parsePersonalNoteList } from "../parsers/notes.parse";
import type { PersonalNoteListQuery, PersonalNoteUpdateInput, PersonalNoteWriteInput } from "../types/notes.types";
const json = (body: unknown) => JSON.stringify(body);
function path(query: PersonalNoteListQuery = {}) { const p=new URLSearchParams(); if(query.includeArchived!=null)p.set("includeArchived",String(query.includeArchived)); if(query.page)p.set("page",String(query.page)); if(query.pageSize)p.set("pageSize",String(query.pageSize)); return p.size?`${API_PATHS.notes.list}?${p}`:API_PATHS.notes.list; }
export const notesApi = {
  list: async (query: PersonalNoteListQuery={},signal?:AbortSignal)=>parsePersonalNoteList(await requestInternalJson(path(query),{signal})),
  byId: async(id:string,signal?:AbortSignal)=>{const v=await requestInternalJsonOrNotFound(API_PATHS.notes.byId(id),{signal}); return v===null?null:parsePersonalNote(v);},
  create: async(input:PersonalNoteWriteInput,signal?:AbortSignal)=>parsePersonalNote(await requestInternalJson(API_PATHS.notes.list,{method:"POST",body:json(input),signal})),
  update: async(id:string,input:PersonalNoteUpdateInput,signal?:AbortSignal)=>parsePersonalNote(await requestInternalJson(API_PATHS.notes.byId(id),{method:"PATCH",body:json(input),signal})),
  archive: async(id:string,rowVersion:string,signal?:AbortSignal)=>parsePersonalNote(await requestInternalJson(API_PATHS.notes.archive(id),{method:"POST",body:json({rowVersion}),signal})),
  restore: async(id:string,rowVersion:string,signal?:AbortSignal)=>parsePersonalNote(await requestInternalJson(API_PATHS.notes.restore(id),{method:"POST",body:json({rowVersion}),signal})),
} as const;
