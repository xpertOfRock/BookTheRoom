import axios from "axios"
import { getCurrentToken } from "./auth";
import i18n from "../i18n";
import { searchTerm } from "../i18n/names";
const API_URL = "https://localhost:6061/api/apartment";

export const fetchApartments = async (filter) => {
  try {
    const params = {
      search:     searchTerm(filter?.search) ?? undefined,
      sortItem:   filter?.sortItem  ?? undefined,
      sortOrder:  filter?.sortOrder ?? undefined,
      countries:  filter?.countries?.length > 0 ? filter.countries.join(",") : undefined,
      minPrice:   filter?.minPrice  ?? undefined,
      maxPrice:   filter?.maxPrice  ?? undefined,
      amenities:  filter?.amenities?.length > 0 ? filter.amenities.join(",") : undefined,
      itemsCount: filter?.itemsCount ?? 9,
      page:       filter?.page       ?? 1,
    };

    // { apartments, page, pageSize, totalCount, totalPages }
    const response = await axios.get(`${API_URL}`, { params });
    return response.data;
  } catch (e) {
    console.error(e);
  }
};

export const fetchUserApartments = async (filter) => {
    try {
      const token = getCurrentToken();
      
      const params = {
        search: searchTerm(filter?.search) ?? undefined,
        sortItem: filter?.sortItem ?? undefined,
        sortOrder: filter?.sortOrder ?? undefined,
        countries: filter?.countries.length > 0 ? filter.countries.join(",") : undefined,
        minPrice: filter?.minPrice ?? undefined,
        maxPrice: filter?.maxPrice ?? undefined,
        itemsCount: filter?.itemsCount ?? 9,
        page: filter?.page ?? 1
      };
  
      const result = await axios.get(`${API_URL}/user-apartments`, { params,       
          headers: {
            'Authorization': `Bearer ${token}`,
          },
        }
      );
      return result.data.apartments;
    } catch (e) {
      console.error(e);
    }
};

export const fetchApartment = async (id) => {  
  try{
      // The endpoint is public, but the token lets the owner see their chats with guests.
      const token = getCurrentToken();
      const response = await axios.get(`${API_URL}/${id}`, {
        headers: token ? { Authorization: `Bearer ${token}` } : {},
      });
      return response.data;
  }catch(e){
      console.error(e);
  }
};

export const postApartment = async (formData) => {
    try {
      const token = getCurrentToken();

      const response = await axios.post(`${API_URL}`, formData, {
        headers: {
        'Content-Type': 'multipart/form-data',
        'Authorization': `Bearer ${token}`,
      },
      });      
      return response.status;
  } catch (error) {   
    console.error('Error occured while creating apartment:', error.response ? error.response.data : error.message);
  }
};


export const putApartment = async (id, formData) => {
  try {
      const token = getCurrentToken();

      const response = await axios.put(`${API_URL}/${id}`, formData, {
          headers: {
          'Content-Type': 'multipart/form-data',
          'Authorization': `Bearer ${token}`,
        },
      });      
    return response.status;
  } catch (error) {   
    console.error('Error occured while creating apartment:', error.response ? error.response.data : error.message);
  }
  try{
    
  }catch(e){
    console.error(e);
  }
};

export const deleteApartment = async(id) => {
  try{
      const token = getCurrentToken();

      const response = await axios.delete(`${API_URL}/${id}`, {
          headers: {
          'Authorization': `Bearer ${token}`,
        },
      });      
      return response.status;
    } catch (error) {   
      console.error(error);
  }
};
// Create / update returning { ok, data } or { ok: false, message } so the form can show
// the server's reason (validation errors used to be swallowed by postApartment/putApartment).
const apartmentError = (error) => {
  const data = error.response?.data;
  if (!error.response) return i18n.t("errors.noServer");
  if (error.response.status === 401) return i18n.t("errors.sessionExpired");
  if (typeof data === "string" && data) return data;
  if (data?.errors && typeof data.errors === "object" && !Array.isArray(data.errors)) {
    return Object.values(data.errors).flat().join(" ");
  }
  return data?.message || data?.ValidationErrors || data?.detail || i18n.t("errors.generic");
};

export const saveApartment = async (id, formData) => {
  try {
    const config = {
      headers: { "Content-Type": "multipart/form-data", Authorization: `Bearer ${getCurrentToken()}` },
    };
    const response = id
      ? await axios.put(`${API_URL}/${id}`, formData, config)
      : await axios.post(API_URL, formData, config);
    return { ok: true, data: response.data };
  } catch (error) {
    console.error(error);
    return { ok: false, message: apartmentError(error) };
  }
};
