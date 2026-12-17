-- Run after the activation SQL from the previous step.
BEGIN;
CREATE OR REPLACE FUNCTION public.device_status_v2(
 p_device_id uuid,p_token text,p_version text,p_alert_status text,
 p_api_status text,p_update_status text,p_enabled boolean,
 p_sunset timestamptz,p_reminder timestamptz,p_confirmed timestamptz,p_autostart boolean
) RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path='' AS $$
BEGIN
 UPDATE public.devices SET last_seen=now(),app_version=left(p_version,32),
 alert_status=left(p_alert_status,32),api_status=left(p_api_status,32),
 update_status=left(p_update_status,32),lightbox_enabled=p_enabled,
 sunset_time=p_sunset,lightbox_reminder_time=p_reminder,
 lightbox_confirmed_at=CASE WHEN p_confirmed IS NULL THEN lightbox_confirmed_at ELSE greatest(lightbox_confirmed_at,least(p_confirmed,now())) END,
 autostart_enabled=p_autostart
 WHERE id=p_device_id AND revoked_at IS NULL AND token_hash=
 encode(sha256(convert_to(p_token,'UTF8')),'hex');
 RETURN FOUND;
END; $$;
REVOKE ALL ON FUNCTION public.device_status_v2(uuid,text,text,text,text,text,boolean,timestamptz,timestamptz,timestamptz,boolean) FROM PUBLIC,anon,authenticated;
GRANT EXECUTE ON FUNCTION public.device_status_v2(uuid,text,text,text,text,text,boolean,timestamptz,timestamptz,timestamptz,boolean) TO anon,authenticated;
-- Do not expose token hashes even to dashboard clients.
REVOKE SELECT ON public.devices FROM authenticated;
GRANT SELECT (id,location_id,computer_name,app_version,last_seen,update_status,alert_status,api_status,active_source,autostart_enabled,lightbox_enabled,sunset_time,lightbox_reminder_time,lightbox_confirmed_at,created_at,activated_at,revoked_at) ON public.devices TO authenticated;
COMMIT;
