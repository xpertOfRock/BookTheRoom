import axios from 'axios';
import { isAuthorized, getCurrentToken } from './auth';

const API_URL = "https://localhost:6061/api/order";

export const getClientToken = async () => {
    try {  
      const response = await axios.get(`${API_URL}/client-token`);
      return response.data;
    } catch (error) {
      console.error(
        "Error fetching client token : ",
        error.response ? error.response.data : error.message
      );
    }
};

export const fetchUserOrders = async (filter) => {

  const token = getCurrentToken();

  try {    
      const params = {
        search: filter?.search || undefined,
        sortItem: filter?.sortItem || undefined,
        sortOrder: filter?.sortOrder || undefined,
        itemsCount: filter?.itemsCount || 9,
        page: filter?.page || 1
      };
  
      const result = await axios.get(`${API_URL}/user-orders`, { params,
        headers: {
            'Authorization': `Bearer ${token}`,
          },
       }           
      );
      return result.data.orders;
    } catch (e) {
      console.error(e);
    }
}

// Guests can book without an account: the token is sent only when the user is logged in.
// Returns the server response for both success and HTTP errors (400/409/500), so the caller
// can show the server's message; network errors (no response) are rethrown.
export const postOrder = async (hotelId, number, orderData) => {
    const token = isAuthorized() ? getCurrentToken() : null;

    try {
        return await axios.post(`${API_URL}/${hotelId}/${number}`,
          orderData,
          {
            headers: token ? { Authorization: `Bearer ${token}` } : {},
          }
        );
    } catch (error) {
        if (error.response) return error.response;
        throw error;
    }
}