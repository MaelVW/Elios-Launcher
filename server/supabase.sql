-- Elios: Datenbank für Konten (Supabase oder selbst betriebenes Supabase).
-- Einmal im SQL-Editor ausführen. Kann gefahrlos wiederholt werden.

-- Profil: nur Anzeigename und Profilbild
create table if not exists public.profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  display_name text not null default '' check (char_length(display_name) <= 40),
  avatar_path text,
  updated_at timestamptz not null default now()
);
alter table public.profiles enable row level security;
drop policy if exists "Profil lesen" on public.profiles;
create policy "Profil lesen" on public.profiles for select to authenticated using (auth.uid() = id);
drop policy if exists "Profil ändern" on public.profiles;
create policy "Profil ändern" on public.profiles for update to authenticated using (auth.uid() = id) with check (auth.uid() = id);

-- Bei jedem neuen Konto ein Profil anlegen
create or replace function public.handle_new_user() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
  insert into public.profiles (id, display_name)
  values (new.id, coalesce(left(new.raw_user_meta_data->>'display_name', 40), ''))
  on conflict (id) do nothing;
  return new;
end $$;
drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created after insert on auth.users
  for each row execute function public.handle_new_user();

-- Profilbilder: öffentlich lesbar, jeder schreibt nur in seinen eigenen Ordner, höchstens 1 MB
insert into storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
values ('avatars', 'avatars', true, 1048576, array['image/png', 'image/jpeg'])
on conflict (id) do update set public = true, file_size_limit = 1048576, allowed_mime_types = array['image/png', 'image/jpeg'];
drop policy if exists "Avatar lesen" on storage.objects;
create policy "Avatar lesen" on storage.objects for select to authenticated
  using (bucket_id = 'avatars' and (storage.foldername(name))[1] = auth.uid()::text);
drop policy if exists "Avatar hochladen" on storage.objects;
create policy "Avatar hochladen" on storage.objects for insert to authenticated
  with check (bucket_id = 'avatars' and (storage.foldername(name))[1] = auth.uid()::text);
drop policy if exists "Avatar ersetzen" on storage.objects;
create policy "Avatar ersetzen" on storage.objects for update to authenticated
  using (bucket_id = 'avatars' and (storage.foldername(name))[1] = auth.uid()::text);
drop policy if exists "Avatar löschen" on storage.objects;
create policy "Avatar löschen" on storage.objects for delete to authenticated
  using (bucket_id = 'avatars' and (storage.foldername(name))[1] = auth.uid()::text);

-- Geräte: eigene Anmeldungen sehen und einzeln beenden
create or replace function public.my_sessions()
returns table (id uuid, created_at timestamptz, updated_at timestamptz, user_agent text, current boolean)
language sql security definer set search_path = '' as $$
  select s.id, s.created_at, s.updated_at, s.user_agent, s.id::text = (auth.jwt() ->> 'session_id')
  from auth.sessions s where s.user_id = auth.uid()
  order by s.updated_at desc nulls last
$$;
create or replace function public.end_session(session_id uuid) returns void
language sql security definer set search_path = '' as $$
  delete from auth.sessions where id = session_id and user_id = auth.uid()
$$;

-- Konto löschen (das Profil verschwindet mit, siehe "on delete cascade")
create or replace function public.delete_me() returns void
language sql security definer set search_path = '' as $$
  delete from auth.users where id = auth.uid()
$$;

revoke all on function public.my_sessions() from public, anon;
revoke all on function public.end_session(uuid) from public, anon;
revoke all on function public.delete_me() from public, anon;
grant execute on function public.my_sessions() to authenticated;
grant execute on function public.end_session(uuid) to authenticated;
grant execute on function public.delete_me() to authenticated;

-- Zugriff über die Daten-Schnittstelle ausdrücklich erlauben (falls "automatisch freigeben" aus ist)
grant usage on schema public to authenticated;
grant select, update (display_name, avatar_path, updated_at) on public.profiles to authenticated;
