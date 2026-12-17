BEGIN;
CREATE TABLE public.announcements(id uuid PRIMARY KEY DEFAULT gen_random_uuid(), title text NOT NULL, body text NOT NULL, priority text NOT NULL CHECK(priority IN ('normal','important','urgent')), revision integer NOT NULL DEFAULT 1, cancelled boolean NOT NULL DEFAULT false, created_at timestamptz NOT NULL DEFAULT now());
CREATE TABLE public.announcement_targets(announcement_id uuid REFERENCES public.announcements(id), device_id uuid REFERENCES public.devices(id), delivered_revision integer DEFAULT 0, read_revision integer DEFAULT 0, delivered_at timestamptz, read_at timestamptz, PRIMARY KEY(announcement_id,device_id));
ALTER TABLE public.announcements ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.announcement_targets ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON public.announcements,public.announcement_targets FROM PUBLIC,anon,authenticated;
GRANT SELECT ON public.announcements,public.announcement_targets TO authenticated;
CREATE POLICY admin_announcements ON public.announcements FOR SELECT TO authenticated USING(public.is_factoria_admin());
CREATE POLICY admin_targets ON public.announcement_targets FOR SELECT TO authenticated USING(public.is_factoria_admin());
CREATE FUNCTION public.send_announcement(p_title text,p_body text,p_priority text,p_locations uuid[]) RETURNS uuid LANGUAGE plpgsql SECURITY DEFINER SET search_path='' AS $$
DECLARE v uuid;
BEGIN
 IF NOT public.is_factoria_admin() THEN RAISE EXCEPTION 'Access denied'; END IF;
 IF length(trim(p_title)) NOT BETWEEN 1 AND 120 OR length(trim(p_body)) NOT BETWEEN 1 AND 4000 THEN RAISE EXCEPTION 'Invalid message'; END IF;
 INSERT INTO public.announcements(title,body,priority) VALUES(p_title,p_body,p_priority) RETURNING id INTO v;
 INSERT INTO public.announcement_targets(announcement_id,device_id) SELECT v,id FROM public.devices WHERE revoked_at IS NULL AND location_id=ANY(p_locations);
 IF NOT FOUND THEN RAISE EXCEPTION 'No recipients'; END IF;
 RETURN v;
END; $$;
CREATE FUNCTION public.edit_announcement(p_id uuid,p_title text,p_body text,p_priority text,p_cancel boolean) RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path='' AS $$
BEGIN
 IF NOT public.is_factoria_admin() THEN RAISE EXCEPTION 'Access denied'; END IF;
 IF length(trim(p_title)) NOT BETWEEN 1 AND 120 OR length(trim(p_body)) NOT BETWEEN 1 AND 4000 THEN RAISE EXCEPTION 'Invalid message'; END IF;
 UPDATE public.announcements SET title=p_title,body=p_body,priority=p_priority,cancelled=p_cancel,revision=revision+1 WHERE id=p_id AND NOT cancelled;
 RETURN FOUND;
END; $$;
CREATE FUNCTION public.fetch_announcements(p_device_id uuid,p_token text) RETURNS jsonb LANGUAGE plpgsql SECURITY DEFINER SET search_path='' AS $$
BEGIN
 IF NOT EXISTS(SELECT 1 FROM public.devices WHERE id=p_device_id AND revoked_at IS NULL AND token_hash=encode(sha256(convert_to(p_token,'UTF8')),'hex')) THEN RAISE EXCEPTION 'Access denied'; END IF;
 UPDATE public.announcement_targets t SET delivered_revision=a.revision,delivered_at=now() FROM public.announcements a WHERE t.announcement_id=a.id AND t.device_id=p_device_id AND t.delivered_revision<a.revision AND NOT a.cancelled;
 RETURN coalesce((SELECT jsonb_agg(jsonb_build_object('id',a.id,'title',a.title,'body',a.body,'priority',a.priority,'revision',a.revision) ORDER BY CASE a.priority WHEN 'urgent' THEN 0 WHEN 'important' THEN 1 ELSE 2 END,a.created_at) FROM public.announcements a JOIN public.announcement_targets t ON t.announcement_id=a.id WHERE t.device_id=p_device_id AND NOT a.cancelled AND t.read_revision<a.revision),'[]'::jsonb);
END; $$;
CREATE FUNCTION public.read_announcement(p_device_id uuid,p_token text,p_id uuid,p_revision integer) RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path='' AS $$
BEGIN
 IF NOT EXISTS(SELECT 1 FROM public.devices WHERE id=p_device_id AND revoked_at IS NULL AND token_hash=encode(sha256(convert_to(p_token,'UTF8')),'hex')) THEN RAISE EXCEPTION 'Access denied'; END IF;
 UPDATE public.announcement_targets t SET read_revision=p_revision,read_at=now() FROM public.announcements a WHERE a.id=p_id AND t.announcement_id=a.id AND t.device_id=p_device_id AND a.revision=p_revision AND NOT a.cancelled;
 RETURN FOUND;
END; $$;
REVOKE ALL ON FUNCTION public.send_announcement(text,text,text,uuid[]),public.edit_announcement(uuid,text,text,text,boolean),public.fetch_announcements(uuid,text),public.read_announcement(uuid,text,uuid,integer) FROM PUBLIC,anon,authenticated;
GRANT EXECUTE ON FUNCTION public.send_announcement(text,text,text,uuid[]),public.edit_announcement(uuid,text,text,text,boolean) TO authenticated;
GRANT EXECUTE ON FUNCTION public.fetch_announcements(uuid,text),public.read_announcement(uuid,text,uuid,integer) TO anon,authenticated;
COMMIT;
