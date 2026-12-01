import axios from "axios";
import { getCurrentToken } from "./auth";

const API_URL = "https://localhost:6061/api/Chat";

export const postChat = async (data) => {
  try {
    const token = getCurrentToken();
    const response = await axios.post(API_URL, data, {
      headers: {
        'Authorization': `Bearer ${token}`,
        'Content-Type': 'application/json'
      },
    });
    return response;
  } catch (error) {
    console.error('Error creating hotel:', error.response ? error.response.data : error.message);
  }
};

export const fetchChatByApartmentId = async (apartmentId) => {  
  try {
    const token = getCurrentToken();
    const response = await axios.get(`${API_URL}/apartment-chats/${apartmentId}`, {
      headers: {
        'Authorization': `Bearer ${token}`,
      },
    });  
    console.log(response);
    return response.data;
  } catch (e) {
    console.error(e);
  }
};

export const fetchChatById = async (id) => {  
  try {
    const token = getCurrentToken();
    const response = await axios.get(`${API_URL}/${id}`, {
      headers: {
        'Authorization': `Bearer ${token}`,
      },
    });
    return response.data;
  } catch (e) {
    console.error(e);
    // Throw a readable reason instead of returning undefined (which used to surface as
    // "Cannot read properties of undefined" in the chat page).
    const status = e.response?.status;
    if (status === 401) throw new Error("Please log in to see this conversation.");
    if (status === 403) throw new Error("You are not a participant of this conversation.");
    if (status === 404) throw new Error("This conversation does not exist.");
    throw new Error("Failed to load the conversation. Please try again.");
  }
};