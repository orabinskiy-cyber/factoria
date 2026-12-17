BEGIN;
CREATE OR REPLACE FUNCTION public.device_update_channel(p_device_id uuid,p_token text)
RETURNS text LANGUAGE sql STABLE SECURITY DEFINER SET search_path='' AS $$
 SELECT update_channel FROM public.devices
 WHERE id=p_device_id AND revoked_at IS NULL
 AND token_hash=encode(sha256(convert_to(p_token,'UTF8')),'hex');
$$;
REVOKE ALL ON FUNCTION public.device_update_channel(uuid,text) FROM PUBLIC,anon,authenticated;
GRANT EXECUTE ON FUNCTION public.device_update_channel(uuid,text) TO anon,authenticated;
COMMIT;